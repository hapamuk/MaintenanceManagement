using MaintenanceManagement.Application.DTOS.WorkTypeCatalogDtos;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class WorkTypeSubTypeCatalogService : IWorkTypeSubTypeCatalogService
{
    private readonly ApplicationDbContext _db;
    public WorkTypeSubTypeCatalogService(ApplicationDbContext db) => _db = db;

    public async Task<WorkTypeSubTypePoolVm> GetAsync(int typeId, CancellationToken ct = default)
    {
        var types = await _db.WorkTypes.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new WorkTypeCatalogRow { Id=x.Id, Name=x.Name }).ToListAsync(ct);
        if (typeId <= 0 || !types.Any(x => x.Id == typeId)) typeId = types.FirstOrDefault()?.Id ?? 0;
        var vm = new WorkTypeSubTypePoolVm { SelectedWorkTypeId=typeId, Types=types };
        if (typeId == 0) return vm;

        var subTypes = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.IsActive && x.WorkType.IsActive)
            .Select(x => new { x.Id, x.Name, OriginalTypeId=x.WorkTypeId, OriginalTypeName=x.WorkType.Name })
            .OrderBy(x => x.Name).ToListAsync(ct);
        var assignedExtra = await _db.WorkTypeSubTypeLinks.AsNoTracking()
            .Where(x => x.WorkTypeId == typeId && x.IsActive)
            .Select(x => x.WorkSubTypeId).ToListAsync(ct);
        var assignedSet = assignedExtra.ToHashSet();
        foreach (var item in subTypes)
        {
            var row = new WorkSubTypeCatalogRow { Id=item.Id, Name=item.Name,
                OriginalTypeName=item.OriginalTypeName, IsPrimary=item.OriginalTypeId == typeId };
            if (row.IsPrimary || assignedSet.Contains(item.Id)) vm.Assigned.Add(row);
            else vm.Available.Add(row);
        }
        return vm;
    }

    public async Task<int> ChangeAsync(int typeId, IReadOnlyCollection<int> subTypeIds,
        bool assign, CancellationToken ct = default)
    {
        if (typeId <= 0 || subTypeIds == null || subTypeIds.Count == 0)
            throw new InvalidOperationException("İş türü ve en az bir alt tür seçiniz.");
        var ids = subTypeIds.Distinct().ToList();
        if (ids.Any(x => x <= 0)) throw new InvalidOperationException("Geçersiz alt tür seçimi.");
        if (!await _db.WorkTypes.AnyAsync(x => x.Id == typeId && x.IsActive, ct))
            throw new InvalidOperationException("İş türü aktif olmalıdır.");
        var originals = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.IsActive && x.WorkType.IsActive)
            .Select(x => new { x.Id, x.WorkTypeId }).ToListAsync(ct);
        if (originals.Count != ids.Count)
            throw new InvalidOperationException("Seçilen alt türlerden biri geçersiz veya pasif.");
        // Ana bağı koparmıyoruz: mevcut WorkSubType.WorkTypeId ve eski sorgular korunur.
        if (!assign && originals.Any(x => x.WorkTypeId == typeId))
            throw new InvalidOperationException("Bir alt türün ana iş türü bağlantısı kaldırılamaz. Ana türü değiştirmek ayrı bir veri taşıma işlemidir.");
        var extraIds = originals.Where(x => x.WorkTypeId != typeId).Select(x => x.Id).ToList();
        var links = await _db.WorkTypeSubTypeLinks
            .Where(x => x.WorkTypeId == typeId && extraIds.Contains(x.WorkSubTypeId))
            .ToListAsync(ct);
        int changed=0;
        foreach (var subId in extraIds)
        {
            var link = links.FirstOrDefault(x => x.WorkSubTypeId == subId);
            if (link == null)
            {
                if (!assign) continue;
                _db.WorkTypeSubTypeLinks.Add(new WorkTypeSubTypeLink {
                    WorkTypeId=typeId, WorkSubTypeId=subId, IsActive=true });
                changed++;
            }
            else if (link.IsActive != assign) { link.IsActive=assign; changed++; }
        }
        await _db.SaveChangesAsync(ct);
        return changed;
    }
}
