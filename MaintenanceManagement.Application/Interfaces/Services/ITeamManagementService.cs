using MaintenanceManagement.Application.DTOs.TeamManagement;
namespace MaintenanceManagement.Application.Interfaces.Services;
public interface ITeamManagementService
{
    Task<TeamManagementSnapshot> GetSnapshotAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TeamPersonRow>> GetPersonsAsync(int teamId, CancellationToken ct = default);
    Task<int> SaveTeamAsync(SaveTeamCommand command, CancellationToken ct = default);
    Task SetStatusAsync(TeamStatusCommand command, CancellationToken ct = default);
    Task AddMemberAsync(TeamMemberCommand command, CancellationToken ct = default);
    Task RemoveMemberAsync(TeamMemberCommand command, CancellationToken ct = default);
}
