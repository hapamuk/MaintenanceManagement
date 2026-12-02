using System.Data;
using MaintenanceManagement.Application.DTOs.WorkParameters;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>Yalnızca iş alt türü erişim kapsamları ve organizasyon eşleştirmeleri.</summary>
public sealed class WorkAccessV7Service : IWorkAccessV7Service
{
    private readonly ApplicationDbContext _db;
    private readonly IWorkParameterService _parameters;

    public WorkAccessV7Service(ApplicationDbContext db, IWorkParameterService parameters)
    {
        _db = db;
        _parameters = parameters;
    }

    public async Task<WorkAccessOrgVm> GetOrganizationsAsync(int selectedUnitId, CancellationToken ct = default)
    {
        var data = await _parameters.GetPageAsync(ct);
        if (selectedUnitId > 0 && !data.Units.Any(x => x.Id == selectedUnitId)) selectedUnitId = 0;
        return new WorkAccessOrgVm { Parameters = data, SelectedUnitId = selectedUnitId };
    }

    public async Task<WorkAccessRolesVm> GetRolesAsync(int selectedSubTypeId, CancellationToken ct = default)
    {
        var data = await _parameters.GetPageAsync(ct);
        if (selectedSubTypeId > 0 && !data.WorkSubTypes.Any(x => x.Id == selectedSubTypeId && x.IsActive))
            selectedSubTypeId = 0;
        return new WorkAccessRolesVm
        {
            Parameters = data,
            SelectedSubTypeId = selectedSubTypeId,
            Roles = await _db.Roles.AsNoTracking().Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new WorkAccessRoleRow { Id = x.Id, Name = x.Name, Code = x.Code }).ToListAsync(ct),
            ActiveScopes = selectedSubTypeId == 0 ? new() : await _db.Set<WorkSubTypeRoleScope>()
                .AsNoTracking().Where(x => x.WorkSubTypeId == selectedSubTypeId && x.IsActive)
                .Select(x => new WorkAccessRoleScopeRow { RoleId = x.RoleId, Scope = x.Scope }).ToListAsync(ct)
        };
    }

    public async Task<int> ChangeOrganizationsAsync(int unitId, IReadOnlyCollection<int> subTypeIds,
        bool assign, CancellationToken ct = default)
    {
        var ids = Normalize(subTypeIds);
        if (unitId <= 0 || ids.Length == 0) throw new InvalidOperationException("Birim ve en az bir iş alt türü seçiniz.");
        if (!await _db.Units.AnyAsync(x => x.Id == unitId && x.IsActive, ct))
            throw new InvalidOperationException("Birim bulunamadı veya pasif.");
        var subTypes = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.WorkTypeId, x.IsActive, WorkTypeIsActive = x.WorkType.IsActive })
            .ToListAsync(ct);
        if (subTypes.Count != ids.Length || (assign && subTypes.Any(x => !x.IsActive || !x.WorkTypeIsActive)))
            throw new InvalidOperationException("Seçilen iş alt türleri mevcut ve aktif olmalıdır.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var routes = await _db.Set<WorkSubTypeUnitRoute>()
            .Where(x => ids.Contains(x.WorkSubTypeId)).ToListAsync(ct);
        var typeIds = subTypes.Select(s => s.WorkTypeId).Distinct().ToArray();
        var unitTypes = await _db.UnitWorkTypes
            .Where(x => x.UnitId == unitId && typeIds.Contains(x.WorkTypeId))
            .ToListAsync(ct);
        int changed = 0;
        foreach (var sub in subTypes)
        {
            var route = routes.FirstOrDefault(x => x.WorkSubTypeId == sub.Id && x.UnitId == unitId);
            if (assign)
            {
                var unitType = unitTypes.FirstOrDefault(x => x.WorkTypeId == sub.WorkTypeId);
                if (unitType == null)
                {
                    unitType = new UnitWorkType { UnitId = unitId, WorkTypeId = sub.WorkTypeId, IsActive = true };
                    _db.UnitWorkTypes.Add(unitType);
                    unitTypes.Add(unitType);
                }
                else unitType.IsActive = true;
                if (route == null)
                {
                    route = new WorkSubTypeUnitRoute
                    {
                        UnitId = unitId, WorkSubTypeId = sub.Id, IsActive = true,
                        IsDefaultForRequests = false
                    };
                    _db.Set<WorkSubTypeUnitRoute>().Add(route);
                    routes.Add(route);
                    changed++;
                }
                else if (!route.IsActive) { route.IsActive = true; changed++; }
            }
            else if (route != null && route.IsActive) { route.IsActive = false; changed++; }
        }
        // Filtreli tekil indeks gereği tüm varsayılanları önce kaldır ve kaydet.
        foreach (var route in routes) route.IsDefaultForRequests = false;
        await _db.SaveChangesAsync(ct);
        // Her etkilenen alt türde tek varsayılan alıcı bırak; diğer eşleşmeler korunur.
        foreach (var subTypeId in ids)
        {
            var firstActive = routes.Where(x => x.WorkSubTypeId == subTypeId && x.IsActive)
                .OrderBy(x => x.Id).FirstOrDefault();
            if (firstActive != null) firstActive.IsDefaultForRequests = true;
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changed;
    }

    public async Task<int> ChangeRolesAsync(int subTypeId, IReadOnlyCollection<int> roleIds,
        int scope, bool assign, CancellationToken ct = default)
    {
        var ids = Normalize(roleIds);
        if (subTypeId <= 0 || ids.Length == 0 || scope is not (1 or 2))
            throw new InvalidOperationException("Geçerli iş alt türü, kapsam ve rol seçiniz.");
        if (!await _db.WorkSubTypes.AnyAsync(x => x.Id == subTypeId && x.IsActive && x.WorkType.IsActive, ct))
            throw new InvalidOperationException("İş türü ve alt türü aktif olmalıdır.");
        if (assign && await _db.Roles.CountAsync(x => ids.Contains(x.Id) && x.IsActive, ct) != ids.Length)
            throw new InvalidOperationException("Sadece aktif roller atanabilir.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var entries = await _db.Set<WorkSubTypeRoleScope>()
            .Where(x => x.WorkSubTypeId == subTypeId && x.Scope == scope && ids.Contains(x.RoleId))
            .ToListAsync(ct);
        int changed = 0;
        foreach (var roleId in ids)
        {
            var entry = entries.FirstOrDefault(x => x.RoleId == roleId);
            if (entry == null)
            {
                if (!assign) continue;
                _db.Set<WorkSubTypeRoleScope>().Add(new WorkSubTypeRoleScope
                {
                    WorkSubTypeId = subTypeId, RoleId = roleId, Scope = scope, IsActive = true
                });
                changed++;
            }
            else if (entry.IsActive != assign) { entry.IsActive = assign; changed++; }
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changed;
    }

    // V8: Önce rol seçilir, ardından o role bağlı tüm aktif iş alt türleri yönetilir.
    public async Task<WorkAccessRoleCentricVm> GetRoleScopesAsync(
        int selectedRoleId, CancellationToken ct = default)
    {
        var data = await _parameters.GetPageAsync(ct);
        var roles = await _db.Roles.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new WorkAccessRoleRow { Id = x.Id, Name = x.Name, Code = x.Code })
            .ToListAsync(ct);

        if (!roles.Any(x => x.Id == selectedRoleId)) selectedRoleId = 0;

        // Pasif iş türü ve alt türleri yeni atama havuzuna getirilmez.
        var subTypes = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.IsActive && x.WorkType.IsActive)
            .OrderBy(x => x.WorkType.Name).ThenBy(x => x.Name)
            .Select(x => new WorkAccessSubTypeRow
            {
                Id = x.Id,
                WorkTypeId = x.WorkTypeId,
                WorkTypeName = x.WorkType.Name,
                SubTypeName = x.Name
            }).ToListAsync(ct);

        var activeScopes = selectedRoleId == 0
            ? new List<WorkAccessSubTypeScopeRow>()
            : await _db.Set<WorkSubTypeRoleScope>().AsNoTracking()
                .Where(x => x.RoleId == selectedRoleId && x.IsActive)
                .Select(x => new WorkAccessSubTypeScopeRow
                {
                    WorkSubTypeId = x.WorkSubTypeId,
                    Scope = x.Scope
                }).ToListAsync(ct);

        return new WorkAccessRoleCentricVm
        {
            Parameters = data,
            SelectedRoleId = selectedRoleId,
            Roles = roles,
            SubTypes = subTypes,
            ActiveScopes = activeScopes
        };
    }

    // V8: Bir role aynı kapsamda birden fazla iş alt türü toplu atanır/pasifleştirilir.
    // Veriler silinmez; eski bağlantılar tekrar etkinleştirilebilir.
    public async Task<int> ChangeRoleSubTypesAsync(int roleId,
        IReadOnlyCollection<int> subTypeIds, int scope, bool assign,
        CancellationToken ct = default)
    {
        var ids = Normalize(subTypeIds);
        if (roleId <= 0 || ids.Length == 0 || scope is not (1 or 2))
            throw new InvalidOperationException("Rol, iş alt türü ve işlem kapsamı seçiniz.");

        if (!await _db.Roles.AnyAsync(x => x.Id == roleId && x.IsActive, ct))
            throw new InvalidOperationException("Seçilen rol bulunamadı veya pasif.");

        if (assign && await _db.WorkSubTypes.CountAsync(x =>
                ids.Contains(x.Id) && x.IsActive && x.WorkType.IsActive, ct) != ids.Length)
            throw new InvalidOperationException("Yalnızca aktif iş türü ve alt türlerine atama yapılabilir.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existing = await _db.Set<WorkSubTypeRoleScope>()
            .Where(x => x.RoleId == roleId && x.Scope == scope && ids.Contains(x.WorkSubTypeId))
            .ToListAsync(ct);

        var changes = 0;
        foreach (var subTypeId in ids)
        {
            var link = existing.FirstOrDefault(x => x.WorkSubTypeId == subTypeId);
            if (link == null)
            {
                if (!assign) continue;
                _db.Set<WorkSubTypeRoleScope>().Add(new WorkSubTypeRoleScope
                {
                    RoleId = roleId,
                    WorkSubTypeId = subTypeId,
                    Scope = scope,
                    IsActive = true
                });
                changes++;
            }
            else if (link.IsActive != assign)
            {
                link.IsActive = assign;
                changes++;
            }
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changes;
    }

    private static int[] Normalize(IReadOnlyCollection<int> ids)
    {
        var result = ids?.Distinct().ToArray() ?? Array.Empty<int>();
        if (result.Any(x => x <= 0)) throw new InvalidOperationException("Geçersiz kimlik numarası.");
        return result;
    }
}
