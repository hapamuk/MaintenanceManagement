using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.PlannedMaintenanceModule;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Domain.Services;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// Organizasyonun ParentUnitId ağacını kullanır. Kişiye özel demirbaş ataması yoktur.
/// İzin denetimi bilinçli olarak eklenmedi: mevcut aşamada yalnızca oturum + birim kapsamı.
/// </summary>
public sealed class PlannedMaintenanceModuleService : IPlannedMaintenanceModuleService
{
    private readonly ApplicationDbContext _db;
    private readonly IWorkOrderNumberService _numbers;
    private readonly ILogger<PlannedMaintenanceModuleService> _log;
    private const int PageSize = 25;

    public PlannedMaintenanceModuleService(ApplicationDbContext db, IWorkOrderNumberService numbers,
        ILogger<PlannedMaintenanceModuleService> log)
    { _db = db; _numbers = numbers; _log = log; }

    private sealed record UnitNode(int Id, int? ParentId, string Name, OrganizationTypeEnum Type);
    private sealed record Scope(int UnitId, string UnitName, int DepartmentId, string DepartmentName, int[] UnitIds);

    private async Task<Scope> ScopeAsync(int actorId, CancellationToken ct)
    {
        var actor = await _db.Users.AsNoTracking()
            .Where(u => u.Id == actorId && u.IsActive && u.HasSystemAccess)
            .Select(u => new { u.PrimaryUnitId })
            .SingleOrDefaultAsync(ct);
        if (actor == null || actor.PrimaryUnitId <= 0)
            throw new UnauthorizedAccessException("Aktif kullanıcı ve bağlı organizasyon bulunamadı.");
        var unitRecords = await _db.Units.AsNoTracking()
            .Select(u => new { u.Id, u.ParentUnitId, u.Name, u.OrganizationTypeEnum })
            .ToListAsync(ct);
        var nodes = unitRecords.Select(u => new UnitNode(u.Id, u.ParentUnitId, u.Name, u.OrganizationTypeEnum)).ToList();
        var byId = nodes.ToDictionary(n => n.Id);
        if (!byId.TryGetValue(actor.PrimaryUnitId, out var own))
            throw new UnauthorizedAccessException("Kullanıcının birimi bulunamadı.");
        var department = own;
        var visited = new HashSet<int>();
        while (department.Type != OrganizationTypeEnum.DepartmentHeadship)
        {
            if (!visited.Add(department.Id) || !department.ParentId.HasValue ||
                !byId.TryGetValue(department.ParentId.Value, out var parent))
                throw new UnauthorizedAccessException("Daire başkanlığı organizasyon hiyerarşisinde bulunamadı.");
            department = parent;
        }
        // Daire + tüm alt birimleri; yalnızca doğrudan çocukları değil tüm nesilleri içerir.
        var scopeIds = new HashSet<int> { department.Id };
        var pending = new Queue<int>(); pending.Enqueue(department.Id);
        var children = nodes.Where(x => x.ParentId.HasValue)
            .ToLookup(x => x.ParentId!.Value, x => x.Id);
        while (pending.Count > 0)
        {
            foreach (var child in children[pending.Dequeue()])
                if (scopeIds.Add(child)) pending.Enqueue(child);
        }
        return new Scope(own.Id, own.Name, department.Id, department.Name, scopeIds.ToArray());
    }

    private static DateTime ToUtcDate(DateTime date)
    {
        // Tarayıcıdan gelen date input, Türkiye yerel takvim günüdür.
        var turkey = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        return TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified), turkey);
    }
    private static void ValidatePeriod(int count, string unit)
    {
        if (count < 1 || (unit switch { "Day" => count > 3650, "Month" => count > 240,
            "Year" => count > 20, _ => true }))
            throw new ValidationException("Geçerli periyot giriniz (Gün 1-3650, Ay 1-240, Yıl 1-20).");
    }
    private static int LegacyDays(int count, string unit) =>
        Math.Min(3650, unit switch { "Day" => count, "Month" => count * 30,
            "Year" => count * 365, _ => count });

    public async Task<MaintenanceCreatePage> CreateOptionsAsync(int actorId, CancellationToken ct)
    {
        var scope = await ScopeAsync(actorId, ct);
        // Mevcut V20 iş emri eşleştirmesi: UnitWorkTypes + WorkSubTypeUnitRoutes.
        var typeIds = await _db.UnitWorkTypes.AsNoTracking()
            .Where(x => x.UnitId == scope.UnitId && x.IsActive && x.WorkType.IsActive)
            .Select(x => x.WorkTypeId).ToArrayAsync(ct);
        var routes = await _db.WorkSubTypeUnitRoutes.AsNoTracking()
            .Where(x => x.UnitId == scope.UnitId && x.IsActive && x.WorkSubType.IsActive)
            .Select(x => new { x.WorkSubTypeId, x.WorkSubType.WorkTypeId,
                x.WorkSubType.Name }).ToListAsync(ct);
        var types = await _db.WorkTypes.AsNoTracking().Where(x => typeIds.Contains(x.Id) && x.IsActive)
            .OrderBy(x => x.Name).Select(x => new MaintenanceOption { Id = x.Id, Name = x.Name })
            .ToListAsync(ct);
        return new MaintenanceCreatePage
        {
            UnitName = scope.UnitName, DepartmentName = scope.DepartmentName,
            Types = types,
            AssetCategories = await _db.AssetCategories.AsNoTracking()
                .Where(c => c.IsActive && _db.Assets.Any(a =>
                    a.AssetKind.AssetCategoryId == c.Id &&
                    scope.UnitIds.Contains(a.UnitId) && a.Status == AssetStatusEnum.Active))
                .OrderBy(c => c.Name)
                .Select(c => new MaintenanceOption { Id = c.Id, Name = c.Name })
                .ToListAsync(ct),
            SubTypes = routes.Where(x => typeIds.Contains(x.WorkTypeId))
                .OrderBy(x => x.Name).Select(x => new MaintenanceOption {
                    Id = x.WorkSubTypeId, ParentId = x.WorkTypeId, Name = x.Name
                }).ToList()
        };
    }

    public async Task<MaintenanceAssetPage> FindAssetsAsync(int actorId, MaintenanceAssetFilter filter, CancellationToken ct)
    {
        filter ??= new MaintenanceAssetFilter();
        var scope = await ScopeAsync(actorId, ct);
        const int pageSize = 20;
        var page = Math.Clamp(filter.Page, 1, 10000);

        static string? Clean(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var value = raw.Trim();
            return value.Length > 100 ? value[..100] : value;
        }

        var code = Clean(filter.Code);
        var name = Clean(filter.AssetName);
        var usingUnit = Clean(filter.UsingUnit);
        var custodian = Clean(filter.Custodian);
        var barcode = Clean(filter.Barcode);
        var nowUtc = DateTime.UtcNow;

        // Yalnızca oturum sahibinin bağlı olduğu daire ve alt birimlerindeki aktif demirbaşlar.
        // Sorumlu organizasyon Asset.UnitId'dir; zimmetli personel filtre için kullanılır,
        // bakımdan sorumlu kişi anlamına gelmez.
        var query = _db.Assets.AsNoTracking()
            .Where(a => scope.UnitIds.Contains(a.UnitId) && a.Status == AssetStatusEnum.Active);
        if (code != null) query = query.Where(a => a.AssetCode.Contains(code));
        if (name != null) query = query.Where(a => a.Name.Contains(name));
        if (filter.CategoryId is > 0)
            query = query.Where(a => a.AssetKind.AssetCategoryId == filter.CategoryId.Value);
        if (usingUnit != null)
            query = query.Where(a => a.UsingUnit != null && a.UsingUnit.Name.Contains(usingUnit));
        if (custodian != null)
            query = query.Where(a => a.AssetUsers.Any(au => au.EndDate == null &&
                au.StartDate <= nowUtc && (au.User.FirstName.Contains(custodian) ||
                au.User.LastName.Contains(custodian) ||
                (au.User.FirstName + " " + au.User.LastName).Contains(custodian))));
        if (barcode != null)
            query = query.Where(a => a.BarcodeNumber != null && a.BarcodeNumber.Contains(barcode));

        var total = await query.CountAsync(ct);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, pageCount);
        var items = await query
            .OrderByDescending(a => a.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new MaintenanceAssetRow
            {
                Id = a.Id,
                Code = a.AssetCode,
                Name = a.Name,
                Category = a.AssetKind.AssetCategory.Name,
                UsingUnit = a.UsingUnit != null ? a.UsingUnit.Name : "",
                Custodian = a.AssetUsers.Where(au => au.EndDate == null && au.StartDate <= nowUtc)
                    .OrderByDescending(au => au.StartDate)
                    .Select(au => au.User.FirstName + " " + au.User.LastName)
                    .FirstOrDefault() ?? "",
                Barcode = a.BarcodeNumber ?? "",
                ResponsibleUnit = a.Unit.Name,
                Status = "Aktif"
            }).ToListAsync(ct);

        return new MaintenanceAssetPage { Page = page, PageSize = pageSize, Total = total, Items = items };
    }

    public async Task<int> CreateAsync(int actorId, MaintenanceCreateCommand command, CancellationToken ct)
    {
        if (command == null) throw new ValidationException("Bakım bilgileri eksik.");
        ValidatePeriod(command.PeriodCount, command.PeriodUnit);
        var ids = (command.AssetIds ?? new List<int>()).Distinct().ToArray();
        if (ids.Length < 1 || ids.Length > 100 || ids.Any(x => x <= 0))
            throw new ValidationException("1-100 arasında demirbaş seçiniz.");
        var scope = await ScopeAsync(actorId, ct);
        var subType = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.Id == command.WorkSubTypeId && x.WorkTypeId == command.WorkTypeId && x.IsActive)
            .Select(x => new { x.Id, x.Name }).SingleOrDefaultAsync(ct);
        if (subType == null || !await _db.UnitWorkTypes.AsNoTracking()
                .AnyAsync(x => x.UnitId == scope.UnitId && x.WorkTypeId == command.WorkTypeId && x.IsActive, ct)
            || !await _db.WorkSubTypeUnitRoutes.AsNoTracking()
                .AnyAsync(x => x.UnitId == scope.UnitId && x.WorkSubTypeId == command.WorkSubTypeId && x.IsActive, ct))
            throw new ValidationException("İş türü ve alt türü kendi biriminize tanımlı olmalıdır.");
        if (command.ReferenceDate.Year < 2000 || command.ReferenceDate.Date > DateTime.Today.AddDays(3650))
            throw new ValidationException("Referans tarihi geçersiz.");
        var anchor = ToUtcDate(command.ReferenceDate);
        var nextDate = PlannedMaintenanceCalendar.Next(anchor, command.PeriodCount, command.PeriodUnit);
        var now = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var assets = await _db.Assets.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && scope.UnitIds.Contains(x.UnitId) && x.Status == AssetStatusEnum.Active)
            .Select(x => new { x.Id, x.Name }).ToListAsync(ct);
        if (assets.Count != ids.Length)
            throw new ValidationException("Demirbaşların tamamı daire başkanlığınızın aktif envanterinde bulunmalıdır.");
        var existingIds = await _db.PlannedMaintenances.AsNoTracking()
            .Where(x => ids.Contains(x.AssetId) && x.WorkSubTypeId == command.WorkSubTypeId && x.IsActive)
            .Select(x => x.AssetId).ToListAsync(ct);
        if (existingIds.Count > 0)
            throw new ValidationException("Seçilen demirbaşlardan birinde aynı iş alt türü için aktif bakım planı zaten mevcut.");
        foreach (var asset in assets)
        {
            var name = $"{subType.Name} - {asset.Name}";
            if (name.Length > 200) name = name[..200];
            _db.PlannedMaintenances.Add(new PlannedMaintenance {
                Name = name, AssetId = asset.Id, UnitId = scope.UnitId,
                WorkSubTypeId = subType.Id, CreatedByUserId = actorId,
                PeriodCount = command.PeriodCount, PeriodUnit = command.PeriodUnit,
                PeriodDays = LegacyDays(command.PeriodCount, command.PeriodUnit),
                AnchorDate = anchor,
                LastMaintenanceDate = command.IsPreviousMaintenanceDate ? anchor : null,
                NextMaintenanceDate = nextDate, Description = command.Description?.Trim(),
                IsActive = true, CreatedAt = now
            });
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ids.Length;
    }

    private static IQueryable<PlannedMaintenance> ApplyStatus(
        IQueryable<PlannedMaintenance> query, string status, DateTime now)
    {
        return status switch {
            "active" => query.Where(x => x.IsActive),
            "inactive" => query.Where(x => !x.IsActive),
            "overdue" => query.Where(x => x.IsActive && x.NextMaintenanceDate < now &&
                !x.WorkOrders.Any(w => w.Status == WorkStatusEnum.New || w.Status == WorkStatusEnum.InProgress || w.Status == WorkStatusEnum.PendingApproval)),
            "upcoming" => query.Where(x => x.IsActive && x.NextMaintenanceDate >= now && x.NextMaintenanceDate <= now.AddDays(30)),
            _ => query
        };
    }

    public async Task<MaintenanceListPage> ListAsync(int actorId, MaintenanceListFilter filter, CancellationToken ct)
    {
        var scope = await ScopeAsync(actorId, ct);
        filter ??= new MaintenanceListFilter();
        filter.Page = Math.Clamp(filter.Page, 1, 100000);
        var now = DateTime.UtcNow;
        var scoped = _db.PlannedMaintenances.AsNoTracking()
            .Where(x => scope.UnitIds.Contains(x.Asset.UnitId));
        static string? Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim();
            return value.Length > 100 ? value[..100] : value;
        }
        var search = Clean(filter.Search);
        var code = Clean(filter.Code);
        var assetName = Clean(filter.AssetName);
        var usingUnit = Clean(filter.UsingUnit);
        var custodian = Clean(filter.Custodian);
        var barcode = Clean(filter.Barcode);
        var subType = Clean(filter.SubType);
        var workUnit = Clean(filter.WorkUnit);
        var orderNumber = Clean(filter.WorkOrderNumber);

        // Geniş listeyi belleğe yüklemiyoruz; filtre, sayım ve sayfalama SQL tarafında.
        if (search != null)
            scoped = scoped.Where(x => x.Asset.Name.Contains(search) || x.Asset.AssetCode.Contains(search)
                || (x.Asset.BarcodeNumber != null && x.Asset.BarcodeNumber.Contains(search))
                || x.WorkSubType.Name.Contains(search));
        if (code != null) scoped = scoped.Where(x => x.Asset.AssetCode.Contains(code));
        if (assetName != null) scoped = scoped.Where(x => x.Asset.Name.Contains(assetName));
        if (filter.CategoryId is > 0)
            scoped = scoped.Where(x => x.Asset.AssetKind.AssetCategoryId == filter.CategoryId.Value);
        if (usingUnit != null)
            scoped = scoped.Where(x => x.Asset.UsingUnit != null && x.Asset.UsingUnit.Name.Contains(usingUnit));
        if (custodian != null)
            scoped = scoped.Where(x => x.Asset.AssetUsers.Any(au => au.EndDate == null && au.StartDate <= now &&
                (au.User.FirstName.Contains(custodian) || au.User.LastName.Contains(custodian) ||
                (au.User.FirstName + " " + au.User.LastName).Contains(custodian))));
        if (barcode != null)
            scoped = scoped.Where(x => x.Asset.BarcodeNumber != null && x.Asset.BarcodeNumber.Contains(barcode));
        if (subType != null) scoped = scoped.Where(x => x.WorkSubType.Name.Contains(subType));
        if (workUnit != null) scoped = scoped.Where(x => x.Unit.Name.Contains(workUnit));
        if (filter.PeriodUnit is "Day" or "Month" or "Year")
            scoped = scoped.Where(x => x.PeriodUnit == filter.PeriodUnit);
        if (filter.LastMaintenanceFrom.HasValue)
        {
            var fromUtc = ToUtcDate(filter.LastMaintenanceFrom.Value);
            scoped = scoped.Where(x => x.LastMaintenanceDate >= fromUtc);
        }
        if (filter.NextMaintenanceUntil.HasValue)
        {
            // Tarih alanındaki seçilen günün 23:59:59'una kadar dahildir (TR).
            var untilUtcExclusive = ToUtcDate(filter.NextMaintenanceUntil.Value.Date.AddDays(1));
            scoped = scoped.Where(x => x.NextMaintenanceDate < untilUtcExclusive);
        }
        if (orderNumber != null)
            scoped = scoped.Where(x => x.WorkOrders.Any(w => w.WorkOrderNumber.Contains(orderNumber)));

        var filtered = ApplyStatus(scoped, filter.Status ?? "all", now);
        var total = await filtered.CountAsync(ct);
        var pageCount = Math.Max(1, (total + PageSize - 1) / PageSize);
        filter.Page = Math.Min(filter.Page, pageCount);
        var rows = await filtered.OrderByDescending(x => x.IsActive).ThenBy(x => x.NextMaintenanceDate)
            .ThenBy(x => x.Id).Skip((filter.Page - 1) * PageSize).Take(PageSize)
            .Select(x => new MaintenancePlanRow {
                Id = x.Id, AssetId = x.AssetId, WorkUnitId = x.UnitId,
                AssetName = x.Asset.Name, AssetCode = x.Asset.AssetCode,
                Barcode = x.Asset.BarcodeNumber ?? "",
                Category = x.Asset.AssetKind.AssetCategory.Name,
                UsingUnit = x.Asset.UsingUnit != null ? x.Asset.UsingUnit.Name : "",
                Custodian = x.Asset.AssetUsers.Where(au => au.EndDate == null && au.StartDate <= now)
                    .OrderByDescending(au => au.StartDate)
                    .Select(au => au.User.FirstName + " " + au.User.LastName).FirstOrDefault() ?? "",
                AssetUnit = x.Asset.Unit.Name, WorkUnit = x.Unit.Name,
                SubType = x.WorkSubType.Name, PeriodCount = x.PeriodCount,
                PeriodUnit = x.PeriodUnit, LastMaintenanceDate = x.LastMaintenanceDate,
                NextMaintenanceDate = x.NextMaintenanceDate, IsActive = x.IsActive,
                HasOpenOrder = x.WorkOrders.Any(w => w.Status == WorkStatusEnum.New ||
                    w.Status == WorkStatusEnum.InProgress || w.Status == WorkStatusEnum.PendingApproval),
                LatestWorkOrderId = x.WorkOrders.OrderByDescending(w => w.Id)
                    .Select(w => (int?)w.Id).FirstOrDefault(),
                LatestWorkOrderNumber = x.WorkOrders.OrderByDescending(w => w.Id)
                    .Select(w => w.WorkOrderNumber).FirstOrDefault()
            }).ToListAsync(ct);
        var activeCount = await scoped.CountAsync(x => x.IsActive, ct);
        var overdueCount = await ApplyStatus(scoped, "overdue", now).CountAsync(ct);
        var upcomingCount = await ApplyStatus(scoped, "upcoming", now).CountAsync(ct);
        // Kategori menüsü yalnızca kullanıcının daire kapsamındaki planlara ait kategorileri sunar.
        var categoryIds = _db.PlannedMaintenances.AsNoTracking()
            .Where(x => scope.UnitIds.Contains(x.Asset.UnitId))
            .Select(x => x.Asset.AssetKind.AssetCategoryId);
        var categories = await _db.AssetCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .OrderBy(c => c.Name)
            .Select(c => new MaintenanceOption { Id = c.Id, Name = c.Name }).ToListAsync(ct);
        return new MaintenanceListPage {
            DepartmentName = scope.DepartmentName, CurrentUnitName = scope.UnitName, CurrentUnitId = scope.UnitId,
            Filter = filter, Items = rows, AssetCategories = categories,
            Page = filter.Page, PageCount = pageCount,
            TotalCount = total, ActiveCount = activeCount, OverdueCount = overdueCount,
            UpcomingCount = upcomingCount
        };
    }

    public async Task<MaintenanceEditPage?> EditOptionsAsync(int actorId, int planId, CancellationToken ct)
    {
        var scope = await ScopeAsync(actorId, ct);
        var x = await _db.PlannedMaintenances.AsNoTracking()
            .Where(p => p.Id == planId && scope.UnitIds.Contains(p.Asset.UnitId) && p.UnitId == scope.UnitId)
            .Select(p => new { p.Id, p.AssetId, AssetName = p.Asset.Name,
                Barcode = p.Asset.BarcodeNumber ?? p.Asset.AssetCode,
                p.PeriodCount, p.PeriodUnit, p.AnchorDate, p.LastMaintenanceDate, p.NextMaintenanceDate,
                p.IsActive, p.Description, SubType = p.WorkSubType.Name,
                AssetUnit = p.Asset.Unit.Name, WorkUnit = p.Unit.Name,
                HasOpenOrder = p.WorkOrders.Any(w => w.Status == WorkStatusEnum.New ||
                    w.Status == WorkStatusEnum.InProgress || w.Status == WorkStatusEnum.PendingApproval) })
            .SingleOrDefaultAsync(ct);
        if (x == null) return null;
        return new MaintenanceEditPage {
            Plan = new MaintenancePlanRow { Id = x.Id, AssetId = x.AssetId,
                AssetName = x.AssetName, Barcode = x.Barcode, AssetUnit = x.AssetUnit,
                WorkUnit = x.WorkUnit, SubType = x.SubType, PeriodCount = x.PeriodCount,
                PeriodUnit = x.PeriodUnit, AnchorDate = x.AnchorDate, IsActive = x.IsActive, HasOpenOrder = x.HasOpenOrder,
                LastMaintenanceDate = x.LastMaintenanceDate, NextMaintenanceDate = x.NextMaintenanceDate },
            Input = new MaintenanceEditCommand { Id = x.Id, PeriodCount = x.PeriodCount,
                PeriodUnit = x.PeriodUnit, IsActive = x.IsActive, Description = x.Description },
            Description = x.Description
        };
    }

    public async Task UpdateAsync(int actorId, MaintenanceEditCommand input, CancellationToken ct)
    {
        if (input == null) throw new ValidationException("Bilgiler eksik.");
        ValidatePeriod(input.PeriodCount, input.PeriodUnit);
        var scope = await ScopeAsync(actorId, ct);
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var plan = await _db.PlannedMaintenances.Include(x => x.Asset)
            .SingleOrDefaultAsync(x => x.Id == input.Id, ct)
            ?? throw new ValidationException("Bakım planı bulunamadı.");
        if (!scope.UnitIds.Contains(plan.Asset.UnitId) || plan.UnitId != scope.UnitId)
            throw new UnauthorizedAccessException("Yalnızca kendi biriminizin oluşturduğu bakım planını değiştirebilirsiniz.");
        var existing = await _db.PlannedMaintenances.AsNoTracking().AnyAsync(x =>
            x.Id != plan.Id && x.AssetId == plan.AssetId && x.WorkSubTypeId == plan.WorkSubTypeId &&
            x.IsActive && input.IsActive, ct);
        if (existing) throw new ValidationException("Bu demirbaş ve iş alt türü için zaten aktif plan var.");
        var open = await _db.WorkOrders.AnyAsync(x => x.PlannedMaintenanceId == plan.Id &&
            (x.Status == WorkStatusEnum.New || x.Status == WorkStatusEnum.InProgress ||
             x.Status == WorkStatusEnum.PendingApproval), ct);
        var changed = plan.PeriodCount != input.PeriodCount || plan.PeriodUnit != input.PeriodUnit;
        plan.PeriodCount = input.PeriodCount;
        plan.PeriodUnit = input.PeriodUnit;
        plan.PeriodDays = LegacyDays(input.PeriodCount, input.PeriodUnit);
        plan.Description = input.Description?.Trim();
        plan.IsActive = input.IsActive;
        // Açık işin dönemi değişmez. Yeni periyot, iş tamamlanıp onaylandığında devreye girer.
        if (!open && (changed || input.IsActive))
        {
            var reference = plan.LastMaintenanceDate ?? plan.AnchorDate;
            plan.NextMaintenanceDate = PlannedMaintenanceCalendar.Next(reference, input.PeriodCount, input.PeriodUnit);
        }
        plan.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<MaintenanceHistoryPage> HistoryAsync(int assetId, CancellationToken ct)
    {
        var plans = await _db.PlannedMaintenances.AsNoTracking()
            .Where(x => x.AssetId == assetId).OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.NextMaintenanceDate).Take(100)
            .Select(x => new MaintenancePlanRow {
                Id = x.Id, AssetId = x.AssetId, WorkUnitId = x.UnitId, AssetName = x.Asset.Name,
                Barcode = x.Asset.BarcodeNumber ?? x.Asset.AssetCode,
                SubType = x.WorkSubType.Name, WorkUnit = x.Unit.Name,
                PeriodCount = x.PeriodCount, PeriodUnit = x.PeriodUnit,
                LastMaintenanceDate = x.LastMaintenanceDate, NextMaintenanceDate = x.NextMaintenanceDate,
                IsActive = x.IsActive
            }).ToListAsync(ct);
        var completed = await _db.WorkOrders.AsNoTracking()
            .Where(x => x.AssetId == assetId && x.PlannedMaintenanceId.HasValue &&
                x.Status == WorkStatusEnum.Completed)
            .OrderByDescending(x => x.CompletedAt).ThenByDescending(x => x.Id).Take(100)
            .Select(x => new MaintenanceHistoryRow {
                CompletedAt = x.CompletedAt ?? x.CreatedAt, SubType = x.WorkSubType.Name,
                WorkUnit = x.ResponsibleUnit.Name, WorkOrderId = x.Id,
                WorkOrderNumber = x.WorkOrderNumber,
                ApprovedBy = x.ApprovedByUser == null ? "—" : x.ApprovedByUser.FirstName + " " + x.ApprovedByUser.LastName
            }).ToListAsync(ct);
        // Kart sayaçları listenin ilk 100 kaydına göre değil, SQL COUNT ile hesaplanır.
        var activePlanCount = await _db.PlannedMaintenances.AsNoTracking()
            .CountAsync(x => x.AssetId == assetId && x.IsActive, ct);
        var completedCount = await _db.WorkOrders.AsNoTracking()
            .CountAsync(x => x.AssetId == assetId && x.PlannedMaintenanceId.HasValue &&
                x.Status == WorkStatusEnum.Completed, ct);
        return new MaintenanceHistoryPage {
            Plans = plans, Completed = completed,
            ActivePlanCount = activePlanCount, CompletedCount = completedCount
        };
    }

    public async Task<int> DispatchDueAsync(CancellationToken ct)
    {
        // 2.000 kullanıcıdan bağımsız, üst sınırı olan arka plan partisi.
        var now = DateTime.UtcNow;
        var dueIds = await _db.PlannedMaintenances.AsNoTracking()
            .Where(p => p.IsActive && p.NextMaintenanceDate <= now &&
                !p.WorkOrders.Any(w => w.Status == WorkStatusEnum.New || w.Status == WorkStatusEnum.InProgress || w.Status == WorkStatusEnum.PendingApproval) &&
                !_db.PlannedMaintenanceDispatches.Any(d => d.PlannedMaintenanceId == p.Id && d.ScheduledForUtc == p.NextMaintenanceDate))
            .OrderBy(p => p.NextMaintenanceDate).ThenBy(p => p.Id)
            .Select(p => p.Id).Take(100).ToListAsync(ct);
        var created = 0;
        foreach (var planId in dueIds)
        {
            ct.ThrowIfCancellationRequested();
            try { if (await DispatchOneAsync(planId, ct)) created++; }
            catch (DbUpdateException ex) {
                // Benzersiz (PlanId, dönem) SQL index'i çoklu sunucuda mükerrer iş oluşturulmasını engeller.
                _db.ChangeTracker.Clear();
                _log.LogWarning(ex, "Planlı bakım {PlanId} dağıtımında veritabanı çakışması.", planId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _db.ChangeTracker.Clear();
                _log.LogError(ex, "Planlı bakım {PlanId} dağıtımı başarısız; diğer planlara devam ediliyor.", planId);
            }
        }
        return created;
    }

    private async Task<bool> DispatchOneAsync(int planId, CancellationToken ct)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var plan = await _db.PlannedMaintenances.SingleOrDefaultAsync(x => x.Id == planId, ct);
        if (plan == null || !plan.IsActive || plan.NextMaintenanceDate > DateTime.UtcNow) return false;
        var date = plan.NextMaintenanceDate;
        if (await _db.PlannedMaintenanceDispatches.AnyAsync(x =>
            x.PlannedMaintenanceId == plan.Id && x.ScheduledForUtc == date, ct)) return false;
        if (await _db.WorkOrders.AnyAsync(w => w.PlannedMaintenanceId == plan.Id &&
            (w.Status == WorkStatusEnum.New || w.Status == WorkStatusEnum.InProgress ||
             w.Status == WorkStatusEnum.PendingApproval), ct)) return false;
        var creator = await _db.Users.AsNoTracking()
            .Where(u => u.Id == plan.CreatedByUserId && u.IsActive && u.HasSystemAccess)
            .Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
        // Plan sahibi artık aktif değilse birimin mevcut aktif kullanıcısı kullanılır.
        creator ??= await _db.Users.AsNoTracking()
            .Where(u => u.PrimaryUnitId == plan.UnitId && u.IsActive && u.HasSystemAccess)
            .OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
        if (!creator.HasValue)
        {
            _log.LogWarning("Planlı bakım {PlanId}: aktif oluşturucu kullanıcı bulunamadı.", plan.Id);
            return false;
        }
        var subType = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.Id == plan.WorkSubTypeId).Select(x => x.Name).FirstOrDefaultAsync(ct);
        if (subType == null) return false;
        var order = new WorkOrder {
            WorkOrderNumber = await _numbers.NextAsync(ct), Title = subType.Length > 200 ? subType[..200] : subType,
            Description = plan.Description, AssetId = plan.AssetId, PlannedMaintenanceId = plan.Id,
            ResponsibleUnitId = plan.UnitId, TeamId = null, WorkSubTypeId = plan.WorkSubTypeId,
            CreatedByUserId = creator.Value, Status = WorkStatusEnum.New,
            Priority = WorkPriorityEnum.Normal, PlannedStartDate = date,
            CreatedAt = DateTime.UtcNow
        };
        _db.WorkOrders.Add(order);
        await _db.SaveChangesAsync(ct);
        order.WorkOrderNumber = await _numbers.FinalizeAsync(order.Id, ct);
        _db.PlannedMaintenanceDispatches.Add(new PlannedMaintenanceDispatch {
            PlannedMaintenanceId = plan.Id, ScheduledForUtc = date,
            WorkOrderId = order.Id, CreatedAt = DateTime.UtcNow
        });
        _db.WorkOrderStatusHistories.Add(new WorkOrderStatusHistory {
            WorkOrderId = order.Id, PreviousStatus = null, NewStatus = WorkStatusEnum.New,
            ChangedByUserId = creator.Value, ChangedAt = DateTime.UtcNow,
            Description = "Sistem tarafından planlı bakım periyoduna göre otomatik oluşturuldu."
        });
        _db.WorkOrderActions.Add(new WorkOrderAction {
            WorkOrderId = order.Id, PerformedByUserId = creator.Value,
            PerformedAt = DateTime.UtcNow,
            Description = $"Otomatik planlı bakım. Plan: {plan.Id}; demirbaş: {plan.AssetId}; dönem: {date:yyyy-MM-dd}."
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
