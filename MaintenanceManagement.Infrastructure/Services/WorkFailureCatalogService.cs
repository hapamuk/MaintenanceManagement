using System.Data;
using MaintenanceManagement.Application.DTOS.WorkFailureCatalogDtos;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// Eski WorkFailureReason.WorkSubTypeId ve WorkResolutionResult.WorkFailureReasonId
/// değerleri silinmez. Yeni eşleştirmeler mevcut ilk ilişkiyi pasifleştirebilir.
/// </summary>
public sealed class WorkFailureCatalogService : IWorkFailureCatalogService
{
    private readonly ApplicationDbContext _db;
    public WorkFailureCatalogService(ApplicationDbContext db) => _db = db;

    public async Task<FailureReasonsPoolVm> GetReasonsAsync(int subTypeId, CancellationToken ct = default)
    {
        var subTypes = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.IsActive && x.WorkType.IsActive)
            .OrderBy(x => x.WorkType.Name).ThenBy(x => x.Name)
            .Select(x => new CatalogOption
            {
                Id = x.Id, Name = x.WorkType.Name + " / " + x.Name, IsActive = x.IsActive
            }).ToListAsync(ct);
        if (subTypeId != 0 && !subTypes.Any(x => x.Id == subTypeId)) subTypeId = 0;

        var reasons = await _db.WorkFailureReasons.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.IsActive, x.WorkSubTypeId, Origin = x.WorkSubType.Name })
            .ToListAsync(ct);
        var links = subTypeId == 0 ? new List<WorkSubTypeFailureReasonLink>()
            : await _db.Set<WorkSubTypeFailureReasonLink>().AsNoTracking()
                .Where(x => x.WorkSubTypeId == subTypeId).ToListAsync(ct);
        var linkMap = links.ToDictionary(x => x.WorkFailureReasonId);
        return new FailureReasonsPoolVm
        {
            SelectedSubTypeId = subTypeId,
            SubTypes = subTypes,
            Causes = reasons.Select(x => new CatalogEntry
            {
                Id = x.Id, Name = x.Name, Origin = x.Origin,
                IsActive = x.IsActive,
                Assigned = subTypeId > 0 &&
                    (linkMap.TryGetValue(x.Id, out var link)
                        ? link.IsActive && x.IsActive
                        : x.WorkSubTypeId == subTypeId && x.IsActive)
            }).ToList()
        };
    }

    public async Task<FailureResultsPoolVm> GetResultsAsync(int reasonId, CancellationToken ct = default)
    {
        var reasons = await _db.WorkFailureReasons.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new CatalogOption { Id = x.Id, Name = x.Name, IsActive = x.IsActive })
            .ToListAsync(ct);
        if (reasonId != 0 && !reasons.Any(x => x.Id == reasonId)) reasonId = 0;

        var results = await _db.WorkResolutionResults.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new { x.Id, x.Name, x.IsActive, x.WorkFailureReasonId, Origin = x.FailureReason.Name })
            .ToListAsync(ct);
        var links = reasonId == 0 ? new List<WorkFailureReasonResultLink>()
            : await _db.Set<WorkFailureReasonResultLink>().AsNoTracking()
                .Where(x => x.WorkFailureReasonId == reasonId).ToListAsync(ct);
        var linkMap = links.ToDictionary(x => x.WorkResolutionResultId);
        return new FailureResultsPoolVm
        {
            SelectedReasonId = reasonId,
            Reasons = reasons,
            Results = results.Select(x => new CatalogEntry
            {
                Id = x.Id, Name = x.Name, Origin = x.Origin,
                IsActive = x.IsActive,
                Assigned = reasonId > 0 &&
                    (linkMap.TryGetValue(x.Id, out var link)
                        ? link.IsActive && x.IsActive
                        : x.WorkFailureReasonId == reasonId && x.IsActive)
            }).ToList()
        };
    }

    // Seçilen alt türün etkin sebepleri: yeni eşleştirme varsa onu, yoksa eski ilişkiyi kullan.
    public async Task<IReadOnlyList<CatalogOption>> GetActiveReasonsForSubTypeAsync(
        int subTypeId, CancellationToken ct = default)
    {
        if (subTypeId <= 0) return Array.Empty<CatalogOption>();
        var vm = await GetReasonsAsync(subTypeId, ct);
        return vm.Causes.Where(x => x.Assigned && x.IsActive)
            .Select(x => new CatalogOption { Id = x.Id, Name = x.Name, IsActive = true })
            .ToList();
    }

    public async Task<IReadOnlyList<CatalogOption>> GetActiveResultsForReasonAsync(
        int reasonId, CancellationToken ct = default)
    {
        if (reasonId <= 0) return Array.Empty<CatalogOption>();
        var vm = await GetResultsAsync(reasonId, ct);
        return vm.Results.Where(x => x.Assigned && x.IsActive)
            .Select(x => new CatalogOption { Id = x.Id, Name = x.Name, IsActive = true })
            .ToList();
    }

    public async Task<bool> IsReasonAllowedForSubTypeAsync(int subTypeId, int reasonId,
        CancellationToken ct = default)
    {
        if (reasonId <= 0) return false;
        return (await GetActiveReasonsForSubTypeAsync(subTypeId, ct)).Any(x => x.Id == reasonId);
    }

    public async Task<bool> IsResultAllowedForReasonAsync(int reasonId, int resultId,
        CancellationToken ct = default)
    {
        if (resultId <= 0) return false;
        return (await GetActiveResultsForReasonAsync(reasonId, ct)).Any(x => x.Id == resultId);
    }

    public async Task<int> ChangeReasonsAsync(int subTypeId, IReadOnlyCollection<int> reasonIds,
        bool assign, CancellationToken ct = default)
    {
        var ids = ValidateIds(reasonIds);
        if (!await _db.WorkSubTypes.AnyAsync(x => x.Id == subTypeId && x.IsActive && x.WorkType.IsActive, ct))
            throw new InvalidOperationException("Aktif iş alt türü seçiniz.");
        var reasons = await _db.WorkFailureReasons.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.IsActive, x.WorkSubTypeId }).ToListAsync(ct);
        if (reasons.Count != ids.Length || (assign && reasons.Any(x => !x.IsActive)))
            throw new InvalidOperationException("Seçilen sebeplerden biri bulunamadı veya pasif.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var links = await _db.Set<WorkSubTypeFailureReasonLink>()
            .Where(x => x.WorkSubTypeId == subTypeId && ids.Contains(x.WorkFailureReasonId))
            .ToListAsync(ct);
        var changes = 0;
        foreach (var reason in reasons)
        {
            var link = links.FirstOrDefault(x => x.WorkFailureReasonId == reason.Id);
            var currentlyAssigned = link != null ? link.IsActive && reason.IsActive
                : reason.WorkSubTypeId == subTypeId && reason.IsActive;
            if (currentlyAssigned == assign) continue;
            if (link == null)
                _db.Set<WorkSubTypeFailureReasonLink>().Add(new WorkSubTypeFailureReasonLink
                { WorkSubTypeId = subTypeId, WorkFailureReasonId = reason.Id, IsActive = assign });
            else link.IsActive = assign;
            changes++;
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changes;
    }

    public async Task<int> ChangeResultsAsync(int reasonId, IReadOnlyCollection<int> resultIds,
        bool assign, CancellationToken ct = default)
    {
        var ids = ValidateIds(resultIds);
        if (!await _db.WorkFailureReasons.AnyAsync(x => x.Id == reasonId && x.IsActive, ct))
            throw new InvalidOperationException("Aktif arıza sebebi seçiniz.");
        var results = await _db.WorkResolutionResults.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.IsActive, x.WorkFailureReasonId }).ToListAsync(ct);
        if (results.Count != ids.Length || (assign && results.Any(x => !x.IsActive)))
            throw new InvalidOperationException("Seçilen sonuçlardan biri bulunamadı veya pasif.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var links = await _db.Set<WorkFailureReasonResultLink>()
            .Where(x => x.WorkFailureReasonId == reasonId && ids.Contains(x.WorkResolutionResultId))
            .ToListAsync(ct);
        var changes = 0;
        foreach (var result in results)
        {
            var link = links.FirstOrDefault(x => x.WorkResolutionResultId == result.Id);
            var currentlyAssigned = link != null ? link.IsActive && result.IsActive
                : result.WorkFailureReasonId == reasonId && result.IsActive;
            if (currentlyAssigned == assign) continue;
            if (link == null)
                _db.Set<WorkFailureReasonResultLink>().Add(new WorkFailureReasonResultLink
                { WorkFailureReasonId = reasonId, WorkResolutionResultId = result.Id, IsActive = assign });
            else link.IsActive = assign;
            changes++;
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changes;
    }

    private static int[] ValidateIds(IReadOnlyCollection<int> ids)
    {
        if (ids == null) throw new InvalidOperationException("Seçim boş olamaz.");
        var result = ids.Distinct().ToArray();
        if (result.Length == 0 || result.Any(x => x <= 0))
            throw new InvalidOperationException("En az bir geçerli kayıt seçiniz.");
        return result;
    }
}
