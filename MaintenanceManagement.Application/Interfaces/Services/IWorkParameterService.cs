using MaintenanceManagement.Application.DTOs.WorkParameters;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkParameterService
{
    Task<WorkParameterIndexVm> GetPageAsync(CancellationToken ct = default);
    Task<int> AddWorkTypeAsync(AddWorkTypeDto dto, CancellationToken ct = default);
    Task<int> AddWorkSubTypeAsync(AddWorkSubTypeDto dto, CancellationToken ct = default);
    Task AddRoutesAsync(AddWorkSubTypeRoutesDto dto, CancellationToken ct = default);
    Task RenameDefinitionAsync(RenameWorkParameterDto dto, CancellationToken ct = default);
    Task AddRouteAsync(AddWorkSubTypeRouteDto dto, CancellationToken ct = default);
    Task AddReasonAsync(AddFailureReasonDto dto, CancellationToken ct = default);
    Task AddResultAsync(AddResolutionResultDto dto, CancellationToken ct = default);
    Task AddRolePermissionAsync(AddWorkSubTypeRoleDto dto, CancellationToken ct = default);
    Task ChangeDefinitionStatusAsync(string kind, int id, bool isActive, CancellationToken ct = default);
    Task ChangeRolePermissionStatusAsync(int id, bool isActive, CancellationToken ct = default);
}
