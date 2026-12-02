using MaintenanceManagement.Application.DTOS.WorkFailureCatalogDtos;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkFailureCatalogService
{
    Task<FailureReasonsPoolVm> GetReasonsAsync(int subTypeId, CancellationToken ct = default);
    Task<FailureResultsPoolVm> GetResultsAsync(int reasonId, CancellationToken ct = default);
    // İş talebi ve iş emri süreçlerinde kullanılacak etkin katalog sorguları.
    Task<IReadOnlyList<CatalogOption>> GetActiveReasonsForSubTypeAsync(int subTypeId, CancellationToken ct = default);
    Task<IReadOnlyList<CatalogOption>> GetActiveResultsForReasonAsync(int reasonId, CancellationToken ct = default);
    Task<bool> IsReasonAllowedForSubTypeAsync(int subTypeId, int reasonId, CancellationToken ct = default);
    Task<bool> IsResultAllowedForReasonAsync(int reasonId, int resultId, CancellationToken ct = default);
    Task<int> ChangeReasonsAsync(int subTypeId, IReadOnlyCollection<int> reasonIds, bool assign, CancellationToken ct = default);
    Task<int> ChangeResultsAsync(int reasonId, IReadOnlyCollection<int> resultIds, bool assign, CancellationToken ct = default);
}
