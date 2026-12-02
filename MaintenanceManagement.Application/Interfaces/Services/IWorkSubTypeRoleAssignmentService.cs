using MaintenanceManagement.Application.DTOs.WorkParameters;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkSubTypeRoleAssignmentService
{
    Task<List<SavedWorkRoleAssignmentRow>> GetSavedAsync(CancellationToken ct = default);
    Task<List<GlobalRoleOptionRow>> GetActiveRolesAsync(CancellationToken ct = default);
    Task<int> SaveAsync(SaveWorkRoleAssignmentsDto dto, CancellationToken ct = default);
    Task ChangeStatusAsync(int id, bool isActive, CancellationToken ct = default);
}
