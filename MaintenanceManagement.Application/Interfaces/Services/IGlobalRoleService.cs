using MaintenanceManagement.Application.DTOs.GlobalRoles;
namespace MaintenanceManagement.Application.Interfaces.Services;
public interface IGlobalRoleService
{
    Task<List<GlobalRoleListItem>> ListAsync(CancellationToken ct = default);
    Task<GlobalRoleListItem?> FindAsync(int id, CancellationToken ct = default);
    Task<int> CreateAsync(SaveGlobalRoleDto dto, CancellationToken ct = default);
    Task UpdateAsync(SaveGlobalRoleDto dto, CancellationToken ct = default);
    Task SetActiveAsync(int id, bool active, CancellationToken ct = default);
}
