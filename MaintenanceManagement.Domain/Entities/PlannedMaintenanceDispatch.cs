using System;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Domain.Entities;

/// <summary>Bir plan ve dönem için yalnızca bir iş emri üretilmesini garantiler.</summary>
public sealed class PlannedMaintenanceDispatch : BaseEntity
{
    public int PlannedMaintenanceId { get; set; }
    public DateTime ScheduledForUtc { get; set; }
    public int WorkOrderId { get; set; }
    public PlannedMaintenance PlannedMaintenance { get; set; } = null!;
    public WorkOrder WorkOrder { get; set; } = null!;
}
