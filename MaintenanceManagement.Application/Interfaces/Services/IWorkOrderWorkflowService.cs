using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrders;

namespace MaintenanceManagement.Application.Interfaces.Services;

/// <summary>
/// İş talebini, personel ataması ve işlem geçmişiyle birlikte iş emrine dönüştürür.
/// Sonraki aşamalardaki saha/stok işlemleri ayrı servislerle bütünleştirilecektir.
/// </summary>
public interface IWorkOrderWorkflowService
{
    Task<int> ConvertAsync(ConvertRequestToWorkOrderDto dto, int actorUserId, CancellationToken ct = default);
    Task StartAsync(int workOrderId, int actorUserId, CancellationToken ct = default);
    Task RecordHoursAsync(WorkOrderWorkEntryDto dto, int actorUserId, CancellationToken ct = default);
}
