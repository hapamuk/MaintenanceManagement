using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using MaintenanceManagement.Application.DTOs.WorkRequests;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkRequestPortalService
{
    Task<PortalOptions> GetOptionsAsync(int userId, CancellationToken ct = default);
    Task<int> CreateAsync(int userId, CreatePortalRequest dto, CancellationToken ct = default);
    Task<IReadOnlyList<PortalRequestRow>> MyRequestsAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<PortalRequestRow>> IncomingAsync(int userId, CancellationToken ct = default);
    Task<PortalRequestDetails?> DetailsAsync(int userId, int id, CancellationToken ct = default);
}
