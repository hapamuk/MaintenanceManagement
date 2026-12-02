using MaintenanceManagement.Application.DTOS.WorkTypeCatalogDtos;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkTypeSubTypeCatalogService
{
    Task<WorkTypeSubTypePoolVm> GetAsync(int typeId, CancellationToken ct = default);
    Task<int> ChangeAsync(int typeId, IReadOnlyCollection<int> subTypeIds, bool assign,
        CancellationToken ct = default);
}
