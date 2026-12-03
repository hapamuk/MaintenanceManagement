using MaintenanceManagement.Application.DTOs.WorkRequests;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkRequestMonitorService
{
    Task<WorkRequestMonitorPage> GetPageAsync(int userId, WorkRequestMonitorFilter filter, CancellationToken ct = default);
    Task<WorkRequestMonitorDetails?> GetDetailsAsync(int userId, int id, CancellationToken ct = default);
}
