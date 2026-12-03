using MaintenanceManagement.Application.DTOs.WorkRequests;
namespace MaintenanceManagement.Application.Interfaces.Services;
public interface IWorkRequestReviewService
{
    Task AddNoteAsync(int userId, WorkRequestReviewCommand command, CancellationToken ct = default);
    Task CancelAsync(int userId, WorkRequestReviewCommand command, CancellationToken ct = default);
    Task<IReadOnlyList<WorkRequestReviewLogRow>> LogsAsync(int userId, int requestId, CancellationToken ct = default);
}
