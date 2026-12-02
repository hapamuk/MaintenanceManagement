using MaintenanceManagement.Application.DTOs.WorkParameters;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkAccessV7Service
{
    // V8: Rol bazlı iş türü / iş alt türü eşleştirmeleri.
    Task<WorkAccessRoleCentricVm> GetRoleScopesAsync(int selectedRoleId, CancellationToken ct = default);
    Task<int> ChangeRoleSubTypesAsync(int roleId, IReadOnlyCollection<int> subTypeIds,
        int scope, bool assign, CancellationToken ct = default);
    Task<WorkAccessOrgVm> GetOrganizationsAsync(int selectedUnitId, CancellationToken ct = default);
    Task<WorkAccessRolesVm> GetRolesAsync(int selectedSubTypeId, CancellationToken ct = default);
    Task<int> ChangeOrganizationsAsync(int unitId, IReadOnlyCollection<int> subTypeIds, bool assign, CancellationToken ct = default);
    Task<int> ChangeRolesAsync(int subTypeId, IReadOnlyCollection<int> roleIds, int scope, bool assign, CancellationToken ct = default);
}
