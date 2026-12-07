using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrderExecution;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkOrderExecutionService
{
    Task<WorkOrderExecutionVm> GetAsync(int orderId,int userId,CancellationToken ct=default);
    Task AddLaborAsync(LaborEntryCommand command,int userId,CancellationToken ct=default);
    Task UpdateLaborAsync(int workOrderId,int laborId,decimal hours,int userId,CancellationToken ct=default);
    Task DeleteLaborAsync(int workOrderId,int laborId,int userId,CancellationToken ct=default);
    Task RemoveAssetAsync(int workOrderId,int assetId,int userId,CancellationToken ct=default);
    Task SaveLaborBatchAsync(LaborBatchCommand command,int userId,CancellationToken ct=default);
    Task SaveExplanationAsync(int workOrderId,string explanation,int userId,CancellationToken ct=default);
    Task AddAssetAsync(AssetWorkCommand command,int userId,CancellationToken ct=default);
    Task SaveDiagnosisAsync(DiagnosisCommand command,int userId,CancellationToken ct=default);
    Task ReserveMaterialAsync(int workOrderId,int warehouseId,int materialId,decimal quantity,int userId,CancellationToken ct=default);
    Task UpdateReservedMaterialAsync(int workOrderId,int reservationId,decimal quantity,int userId,CancellationToken ct=default);
    Task DeleteReservedMaterialAsync(int workOrderId,int reservationId,int userId,CancellationToken ct=default);
    Task<string> UseMaterialAsync(int orderId,int warehouseId,int materialId,decimal quantity,int userId,CancellationToken ct=default);
    Task SubmitAsync(int orderId,int userId,CancellationToken ct=default);
    Task ApproveAsync(int orderId,int userId,CancellationToken ct=default);
    Task ReturnAsync(int orderId,int userId,string reason,CancellationToken ct=default);
    Task EnsureWritableAsync(int orderId,int userId,CancellationToken ct=default);
}
