using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.PlannedMaintenanceModule;

namespace MaintenanceManagement.Application.Interfaces.Services;
public interface IPlannedMaintenanceModuleService
{
    Task<MaintenanceCreatePage> CreateOptionsAsync(int actorId, CancellationToken ct);
    Task<MaintenanceAssetPage> FindAssetsAsync(int actorId, MaintenanceAssetFilter filter, CancellationToken ct);
    Task<int> CreateAsync(int actorId, MaintenanceCreateCommand command, CancellationToken ct);
    Task<MaintenanceListPage> ListAsync(int actorId, MaintenanceListFilter filter, CancellationToken ct);
    Task<MaintenanceEditPage?> EditOptionsAsync(int actorId, int planId, CancellationToken ct);
    Task UpdateAsync(int actorId, MaintenanceEditCommand input, CancellationToken ct);
    Task<MaintenanceHistoryPage> HistoryAsync(int assetId, CancellationToken ct);
    Task<int> DispatchDueAsync(CancellationToken ct);
}
