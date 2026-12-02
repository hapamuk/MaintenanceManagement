using MaintenanceManagement.Application.DTOs.WorkParameters;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class WorkParameterService : IWorkParameterService
{
    private readonly ApplicationDbContext _db;
    public WorkParameterService(ApplicationDbContext db) => _db = db;

    public async Task<WorkParameterIndexVm> GetPageAsync(CancellationToken ct = default)
    {
        return new WorkParameterIndexVm
        {
            WorkTypes = await _db.WorkTypes.AsNoTracking()
                .OrderBy(x => x.Name).Select(x => new SelectRow { Id = x.Id, Name = x.Name, IsActive = x.IsActive }).ToListAsync(ct),
            WorkSubTypes = await _db.WorkSubTypes.AsNoTracking()
                .OrderBy(x => x.Name).Select(x => new SelectRow { Id = x.Id, Name = x.Name, ParentId = x.WorkTypeId, IsActive = x.IsActive }).ToListAsync(ct),
            Units = await _db.Units.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.Name).Select(x => new SelectRow { Id = x.Id, Name = x.Name, ParentId = x.ParentUnitId, IsActive = x.IsActive }).ToListAsync(ct),
            Routes = await _db.Set<WorkSubTypeUnitRoute>().AsNoTracking()
                .OrderBy(x => x.WorkSubType.Name).ThenBy(x => x.Unit.Name)
                .Select(x => new RouteRow { Id = x.Id, WorkSubTypeId = x.WorkSubTypeId, UnitId = x.UnitId,
                    SubTypeName = x.WorkSubType.Name, UnitName = x.Unit.Name, IsDefaultForRequests = x.IsDefaultForRequests, IsActive = x.IsActive }).ToListAsync(ct),
            Reasons = await _db.Set<WorkFailureReason>().AsNoTracking()
                .OrderBy(x => x.Name).Select(x => new ReasonRow { Id = x.Id, WorkSubTypeId = x.WorkSubTypeId,
                    SubTypeName = x.WorkSubType.Name, Name = x.Name, IsActive = x.IsActive }).ToListAsync(ct),
            // Eski ekran DTO'larında UnitId int: global roller için 0 sadece görüntüleme uyumluluğudur.
            // Yeni V6 iş alt türü-rol eşleştirmesi organizasyon alanına ihtiyaç duymaz.
            Roles = await _db.Roles.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.Name).Select(x => new RoleOptionRow { Id = x.Id, Name = x.Name, UnitId = x.UnitId ?? 0 }).ToListAsync(ct),
            Permissions = await _db.Permissions.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.Name).Select(x => new WorkPermissionRow { Id = x.Id, Name = x.Name }).ToListAsync(ct),
            RoleAssignments = await _db.RoleWorkSubTypePermissions.AsNoTracking()
                .OrderBy(x => x.WorkSubType.Name).ThenBy(x => x.Role.Name)
                .Select(x => new WorkSubTypeRoleRow {
                    Id = x.Id, WorkSubTypeId = x.WorkSubTypeId,
                    UnitId = x.Role.UnitId ?? 0, RoleId = x.RoleId, PermissionId = x.PermissionId,
                    SubTypeName = x.WorkSubType.Name, UnitName = x.Role.Unit != null ? x.Role.Unit.Name : "Kurum Geneli",
                    RoleName = x.Role.Name, PermissionName = x.Permission.Name, IsActive = x.IsActive
                }).ToListAsync(ct),
            Results = await _db.Set<WorkResolutionResult>().AsNoTracking()
                .OrderBy(x => x.Name).Select(x => new ResultRow { Id = x.Id, ReasonId = x.WorkFailureReasonId,
                    ReasonName = x.FailureReason.Name, Name = x.Name, IsActive = x.IsActive }).ToListAsync(ct)
        };
    }

    public async Task<int> AddWorkTypeAsync(AddWorkTypeDto dto, CancellationToken ct = default)
    {
        var name = Clean(dto.Name);
        if (await _db.WorkTypes.AnyAsync(x => x.Name == name, ct))
            throw new InvalidOperationException("Aynı isimde iş türü zaten tanımlı.");
        var item = new WorkType { Name = name, IsActive = dto.IsActive };
        _db.WorkTypes.Add(item);
        await _db.SaveChangesAsync(ct);
        return item.Id;
    }

    public async Task<int> AddWorkSubTypeAsync(AddWorkSubTypeDto dto, CancellationToken ct = default)
    {
        var name = Clean(dto.Name);
        if (!await _db.WorkTypes.AnyAsync(x => x.Id == dto.WorkTypeId, ct))
            throw new InvalidOperationException("Geçerli bir iş türü seçiniz.");
        if (await _db.WorkSubTypes.AnyAsync(x => x.WorkTypeId == dto.WorkTypeId && x.Name == name, ct))
            throw new InvalidOperationException("Bu iş türünde aynı isimde alt tür zaten mevcut.");
        if (dto.IsActive && !await _db.WorkTypes.AnyAsync(x => x.Id == dto.WorkTypeId && x.IsActive, ct))
            throw new InvalidOperationException("Alt türü aktif oluşturmak için üst iş türünü aktifleştirin.");
        var item = new WorkSubType { WorkTypeId = dto.WorkTypeId, Name = name, IsActive = dto.IsActive };
        _db.WorkSubTypes.Add(item);
        await _db.SaveChangesAsync(ct);
        return item.Id;
    }

    public async Task AddRouteAsync(AddWorkSubTypeRouteDto dto, CancellationToken ct = default)
    {
        var subType = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.Id == dto.WorkSubTypeId)
            .Select(x => new { x.WorkTypeId }).SingleOrDefaultAsync(ct);
        if (subType is null || !await _db.Units.AnyAsync(x => x.Id == dto.UnitId && x.IsActive, ct))
            throw new InvalidOperationException("Geçerli iş alt türü ve aktif organizasyon seçiniz.");
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Birim-iş türü ilişkisini mevcut UnitWorkType tablosunda oluştur.
        // Böylece yeni tanımlanan alt tür için ayrı bir ekrana geçmek gerekmez.
        var unitWorkType = await _db.UnitWorkTypes.SingleOrDefaultAsync(x =>
            x.WorkTypeId == subType.WorkTypeId && x.UnitId == dto.UnitId, ct);
        if (unitWorkType == null)
        {
            unitWorkType = new UnitWorkType
            {
                WorkTypeId = subType.WorkTypeId,
                UnitId = dto.UnitId,
                IsActive = dto.IsActive
            };
            _db.UnitWorkTypes.Add(unitWorkType);
        }
        else if (dto.IsActive) unitWorkType.IsActive = true;
        var routes = await _db.Set<WorkSubTypeUnitRoute>()
            .Where(x => x.WorkSubTypeId == dto.WorkSubTypeId).ToListAsync(ct);
        var route = routes.FirstOrDefault(x => x.UnitId == dto.UnitId);
        if (route == null)
        {
            route = new WorkSubTypeUnitRoute { WorkSubTypeId = dto.WorkSubTypeId, UnitId = dto.UnitId };
            _db.Set<WorkSubTypeUnitRoute>().Add(route);
        }
        if (dto.IsActive && !await _db.WorkSubTypes.AnyAsync(x => x.Id == dto.WorkSubTypeId && x.IsActive && x.WorkType.IsActive, ct))
            throw new InvalidOperationException("Önce iş türünü ve alt türünü aktifleştirin.");
        route.IsActive = dto.IsActive;
        // Kullanıcı varsayılan alıcı seçmez. Her alt türde ilk aktif bağlanan
        // organizasyon, talebin alıcısı olur. Bu seçim tekil indeksle korunur.
        // Mevcut varsayılan pasifleştirildiyse kalan ilk aktif birim devralır.
        foreach (var item in routes)
            item.IsDefaultForRequests = false;
        // Önce eski tekil varsayılan kaydını kaldır: SQL Server unique filtered index çakışmaz.
        await _db.SaveChangesAsync(ct);
        var active = routes.Where(x => x.IsActive).OrderBy(x => x.Id).ToList();
        if (route.IsActive && !active.Contains(route)) active.Add(route);
        var receiver = active.OrderBy(x => x.Id == 0 ? int.MaxValue : x.Id).FirstOrDefault();
        if (receiver != null) receiver.IsDefaultForRequests = true;
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // V4: Seçili organizasyonları tek transaction içinde kaydet.
    // Bağlantılar eklenir veya yeniden etkinleştirilir; mevcut seçim dışındaki
    // bağlantılar otomatik silinmez/pasifleştirilmez. Bunun için satırdaki durumu kullanın.
    public async Task AddRoutesAsync(AddWorkSubTypeRoutesDto dto, CancellationToken ct = default)
    {
        var ids = dto.UnitIds.Distinct().ToList();
        if (dto.WorkSubTypeId <= 0 || ids.Count == 0 || ids.Any(id => id <= 0))
            throw new InvalidOperationException("Bir iş alt türü ve en az bir organizasyon seçiniz.");
        var sub = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.Id == dto.WorkSubTypeId)
            .Select(x => new { x.WorkTypeId, x.IsActive, TypeIsActive = x.WorkType.IsActive })
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("İş alt türü bulunamadı.");
        if (dto.IsActive && (!sub.IsActive || !sub.TypeIsActive))
            throw new InvalidOperationException("Aktif bağlantı için iş türü ve alt türü aktif olmalı.");
        var count = await _db.Units.AsNoTracking().CountAsync(x => ids.Contains(x.Id) && x.IsActive, ct);
        if (count != ids.Count) throw new InvalidOperationException("Seçilen organizasyonlardan biri aktif değil.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var uwt = await _db.UnitWorkTypes
            .Where(x => x.WorkTypeId == sub.WorkTypeId && ids.Contains(x.UnitId)).ToListAsync(ct);
        foreach (var unitId in ids)
        {
            var link = uwt.FirstOrDefault(x => x.UnitId == unitId);
            if (link == null)
                _db.UnitWorkTypes.Add(new UnitWorkType { WorkTypeId = sub.WorkTypeId, UnitId = unitId, IsActive = dto.IsActive });
            else if (dto.IsActive) link.IsActive = true;
        }
        var routes = await _db.Set<WorkSubTypeUnitRoute>()
            .Where(x => x.WorkSubTypeId == dto.WorkSubTypeId).ToListAsync(ct);
        foreach (var unitId in ids)
        {
            var route = routes.FirstOrDefault(x => x.UnitId == unitId);
            if (route == null)
            {
                route = new WorkSubTypeUnitRoute { WorkSubTypeId = dto.WorkSubTypeId, UnitId = unitId };
                _db.Set<WorkSubTypeUnitRoute>().Add(route);
                routes.Add(route);
            }
            route.IsActive = dto.IsActive;
        }
        // Filtreli tekil indeks: önce tüm varsayılan işaretlerini kaldır.
        foreach (var route in routes) route.IsDefaultForRequests = false;
        await _db.SaveChangesAsync(ct);
        // Sadece bir aktif birim otomatik alıcı olur. Çoklu birimdeki gerçek
        // yönlendirme politikası İş Talebi modülünde ayrıca tamamlanmalıdır.
        var defaultRoute = routes.Where(x => x.IsActive).OrderBy(x => x.Id).FirstOrDefault();
        if (defaultRoute != null)
        {
            defaultRoute.IsDefaultForRequests = true;
            await _db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task RenameDefinitionAsync(RenameWorkParameterDto dto, CancellationToken ct = default)
    {
        var name = Clean(dto.Name);
        switch (dto.Kind)
        {
            case "types":
            {
                if (name.Length > 150) throw new InvalidOperationException("En fazla 150 karakter girebilirsiniz.");
                var item = await _db.WorkTypes.FindAsync(new object[] { dto.Id }, ct)
                    ?? throw new InvalidOperationException("İş türü bulunamadı.");
                if (await _db.WorkTypes.AnyAsync(x => x.Id != dto.Id && x.Name == name, ct))
                    throw new InvalidOperationException("Aynı isimli iş türü zaten mevcut.");
                item.Name = name;
                break;
            }
            case "subtypes":
            {
                if (name.Length > 150) throw new InvalidOperationException("En fazla 150 karakter girebilirsiniz.");
                var item = await _db.WorkSubTypes.FindAsync(new object[] { dto.Id }, ct)
                    ?? throw new InvalidOperationException("İş alt türü bulunamadı.");
                if (await _db.WorkSubTypes.AnyAsync(x => x.Id != dto.Id && x.WorkTypeId == item.WorkTypeId && x.Name == name, ct))
                    throw new InvalidOperationException("Aynı iş türünde bu alt tür zaten var.");
                item.Name = name;
                break;
            }
            case "reasons":
            {
                if (name.Length > 150) throw new InvalidOperationException("En fazla 150 karakter girebilirsiniz.");
                var item = await _db.Set<WorkFailureReason>().FindAsync(new object[] { dto.Id }, ct)
                    ?? throw new InvalidOperationException("Arıza sebebi bulunamadı.");
                if (await _db.Set<WorkFailureReason>().AnyAsync(x => x.Id != dto.Id && x.WorkSubTypeId == item.WorkSubTypeId && x.Name == name, ct))
                    throw new InvalidOperationException("Bu alt türde aynı arıza sebebi zaten var.");
                item.Name = name;
                break;
            }
            case "results":
            {
                var item = await _db.Set<WorkResolutionResult>().FindAsync(new object[] { dto.Id }, ct)
                    ?? throw new InvalidOperationException("Arıza sonucu bulunamadı.");
                if (await _db.Set<WorkResolutionResult>().AnyAsync(x => x.Id != dto.Id && x.WorkFailureReasonId == item.WorkFailureReasonId && x.Name == name, ct))
                    throw new InvalidOperationException("Bu sebepte aynı arıza sonucu zaten var.");
                item.Name = name;
                break;
            }
            default: throw new InvalidOperationException("Bu parametre adı düzenlenemez.");
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddReasonAsync(AddFailureReasonDto dto, CancellationToken ct = default)
    {
        var name = Clean(dto.Name);
        if (!await _db.WorkSubTypes.AnyAsync(x => x.Id == dto.WorkSubTypeId, ct))
            throw new InvalidOperationException("İş alt türü bulunamadı.");
        if (await _db.Set<WorkFailureReason>().AnyAsync(x => x.WorkSubTypeId == dto.WorkSubTypeId && x.Name == name, ct))
            throw new InvalidOperationException("Bu alt türün aynı isimde arıza sebebi mevcut.");
        _db.Set<WorkFailureReason>().Add(new WorkFailureReason { WorkSubTypeId = dto.WorkSubTypeId, Name = name, IsActive = dto.IsActive });
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddResultAsync(AddResolutionResultDto dto, CancellationToken ct = default)
    {
        var name = Clean(dto.Name);
        if (!await _db.Set<WorkFailureReason>().AnyAsync(x => x.Id == dto.WorkFailureReasonId, ct))
            throw new InvalidOperationException("Arıza sebebi bulunamadı.");
        if (await _db.Set<WorkResolutionResult>().AnyAsync(x => x.WorkFailureReasonId == dto.WorkFailureReasonId && x.Name == name, ct))
            throw new InvalidOperationException("Bu arıza sebebi için aynı arıza sonucu mevcut.");
        _db.Set<WorkResolutionResult>().Add(new WorkResolutionResult { WorkFailureReasonId = dto.WorkFailureReasonId, Name = name, IsActive = dto.IsActive });
        await _db.SaveChangesAsync(ct);
    }

    // Burada rol OLUŞTURULMAZ: mevcut Role + Permission + WorkSubType ilişkisi kurulur.
    // Yetkinin uygulanması, talep ve iş emri ekranlarının sonraki entegrasyon aşamasıdır.
    public async Task AddRolePermissionAsync(AddWorkSubTypeRoleDto dto, CancellationToken ct = default)
    {
        var subType = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.Id == dto.WorkSubTypeId)
            .Select(x => new { x.WorkTypeId }).SingleOrDefaultAsync(ct);
        if (subType == null) throw new InvalidOperationException("İş alt türü bulunamadı.");
        if (!await _db.Units.AnyAsync(x => x.Id == dto.UnitId && x.IsActive, ct))
            throw new InvalidOperationException("Organizasyon aktif değil.");
        if (!await _db.Roles.AnyAsync(x => x.Id == dto.RoleId && x.IsActive, ct))
            throw new InvalidOperationException("Seçilen rol aktif olmalıdır.");
        if (!await _db.Permissions.AnyAsync(x => x.Id == dto.PermissionId && x.IsActive, ct))
            throw new InvalidOperationException("İzin aktif değil.");
        if (!await _db.UnitWorkTypes.AnyAsync(x => x.WorkTypeId == subType.WorkTypeId && x.UnitId == dto.UnitId && x.IsActive, ct))
            throw new InvalidOperationException("İş türü önce bu organizasyona bağlanmalı.");
        if (!await _db.Set<WorkSubTypeUnitRoute>().AnyAsync(x => x.WorkSubTypeId == dto.WorkSubTypeId && x.UnitId == dto.UnitId && x.IsActive, ct))
            throw new InvalidOperationException("Önce Organizasyonlar sekmesinde bu alt türü ilgili birime bağlayın.");
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await _db.RoleWorkSubTypePermissions.SingleOrDefaultAsync(x =>
            x.RoleId == dto.RoleId && x.WorkSubTypeId == dto.WorkSubTypeId && x.PermissionId == dto.PermissionId, ct);
        if (existing == null)
        {
            existing = new RoleWorkSubTypePermission {
                RoleId = dto.RoleId, WorkSubTypeId = dto.WorkSubTypeId,
                PermissionId = dto.PermissionId, IsActive = dto.IsActive
            };
            _db.RoleWorkSubTypePermissions.Add(existing);
        }
        else existing.IsActive = dto.IsActive;
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // Parametreler başlangıçta pasiftir. Aktif/pasif değişiklikleri ayrıca yapılabilir.
    public async Task ChangeDefinitionStatusAsync(string kind, int id, bool isActive, CancellationToken ct = default)
    {
        if (id <= 0) throw new InvalidOperationException("Geçersiz kayıt.");
        switch (kind)
        {
            case "types":
            {
                var entity = await _db.WorkTypes.FindAsync(new object[] { id }, ct)
                    ?? throw new InvalidOperationException("İş türü bulunamadı.");
                entity.IsActive = isActive;
                break;
            }
            case "subtypes":
            {
                var entity = await _db.WorkSubTypes.FindAsync(new object[] { id }, ct)
                    ?? throw new InvalidOperationException("İş alt türü bulunamadı.");
                if (isActive && !await _db.WorkTypes.AnyAsync(x => x.Id == entity.WorkTypeId && x.IsActive, ct))
                    throw new InvalidOperationException("Önce üst iş türünü aktifleştirin.");
                entity.IsActive = isActive;
                break;
            }
            case "routes":
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await _db.Set<WorkSubTypeUnitRoute>().SingleOrDefaultAsync(x => x.Id == id, ct)
                    ?? throw new InvalidOperationException("Organizasyon bağlantısı bulunamadı.");
                if (isActive && !await _db.WorkSubTypes.AnyAsync(x => x.Id == entity.WorkSubTypeId && x.IsActive && x.WorkType.IsActive, ct))
                    throw new InvalidOperationException("Önce iş türünü ve alt türünü aktifleştirin.");
                if (isActive)
                {
                    var workTypeId = await _db.WorkSubTypes.Where(x => x.Id == entity.WorkSubTypeId)
                        .Select(x => x.WorkTypeId).SingleAsync(ct);
                    var workTypeUnit = await _db.UnitWorkTypes.SingleOrDefaultAsync(x => x.UnitId == entity.UnitId && x.WorkTypeId == workTypeId, ct);
                    if (workTypeUnit == null)
                    {
                        _db.UnitWorkTypes.Add(new UnitWorkType { UnitId = entity.UnitId, WorkTypeId = workTypeId, IsActive = true });
                    }
                    else workTypeUnit.IsActive = true;
                }
                entity.IsActive = isActive;
                var all = await _db.Set<WorkSubTypeUnitRoute>()
                    .Where(x => x.WorkSubTypeId == entity.WorkSubTypeId).OrderBy(x => x.Id).ToListAsync(ct);
                foreach (var x in all) x.IsDefaultForRequests = false;
                await _db.SaveChangesAsync(ct);
                var receiver = all.FirstOrDefault(x => x.IsActive);
                if (receiver != null) receiver.IsDefaultForRequests = true;
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return;
            }
            case "reasons":
            {
                var entity = await _db.Set<WorkFailureReason>().FindAsync(new object[] { id }, ct)
                    ?? throw new InvalidOperationException("Arıza sebebi bulunamadı.");
                entity.IsActive = isActive;
                break;
            }
            case "results":
            {
                var entity = await _db.Set<WorkResolutionResult>().FindAsync(new object[] { id }, ct)
                    ?? throw new InvalidOperationException("Arıza sonucu bulunamadı.");
                entity.IsActive = isActive;
                break;
            }
            default: throw new InvalidOperationException("Tanımsız parametre türü.");
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task ChangeRolePermissionStatusAsync(int id, bool isActive, CancellationToken ct = default)
    {
        var entity = await _db.RoleWorkSubTypePermissions.SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Rol–iş alt türü eşleştirmesi bulunamadı.");
        entity.IsActive = isActive;
        await _db.SaveChangesAsync(ct);
    }

    private static string Clean(string? value)
    {
        var result = value?.Trim();
        if (string.IsNullOrEmpty(result)) throw new InvalidOperationException("Ad alanı boş olamaz.");
        return result;
    }
}
