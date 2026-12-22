using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrderManagement;
namespace MaintenanceManagement.Application.Interfaces.Services;
public interface IWorkOrderV20Service {
 Task<WorkOrderCreateV20Options> GetCreateOptionsAsync(int actorId, CancellationToken ct=default);
 Task<IReadOnlyList<WorkOrderPersonOption>> CreateTeamMembersAsync(int actorId,int teamId,CancellationToken ct=default);
 Task<int> CreateAsync(int actorId,WorkOrderCreateV20Command dto,CancellationToken ct=default);
 Task<IReadOnlyList<WorkOrderSummaryRow>> FilterAsync(int actorId,WorkOrderMonitorV20Filter filter,CancellationToken ct=default);
 Task<IReadOnlyList<WorkOrderCreateV20Option>> GetAssignmentTeamsAsync(int actorId, int orderId, CancellationToken ct=default);
 Task AssignPoolOrderAsync(int actorId, int orderId, int teamId, IReadOnlyList<int> userIds, CancellationToken ct=default);
 Task<WorkOrderV21Detail?> DetailsAsync(int actorId,int id,CancellationToken ct=default);
}
