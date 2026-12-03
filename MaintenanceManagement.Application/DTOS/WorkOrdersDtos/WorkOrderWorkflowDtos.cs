using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.WorkOrders;

public sealed class ConvertRequestToWorkOrderDto
{
    [Range(1, int.MaxValue)] public int WorkRequestId { get; set; }
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    [MinLength(1, ErrorMessage = "En az bir personel seçilmelidir.")]
    public List<int> AssignedUserIds { get; set; } = new();
    public DateTime? PlannedStartUtc { get; set; }
    public DateTime? PlannedEndUtc { get; set; }
    [StringLength(1000)] public string? EvaluationNote { get; set; }
}

public sealed class WorkOrderWorkEntryDto
{
    [Range(1, int.MaxValue)] public int WorkOrderId { get; set; }
    [Range(1, int.MaxValue)] public int TeamMemberUserId { get; set; }
    [Range(0.01, 24)] public decimal Hours { get; set; }
    [StringLength(1500)] public string? Description { get; set; }
}

public sealed class WorkOrderMaterialUsageDto
{
    public int WorkOrderId { get; set; }
    public int WarehouseId { get; set; }
    public int MaterialId { get; set; }
    // Miktar, malzemenin mevcut ölçü birimi cinsindendir.
    public decimal Quantity { get; set; }
    public string? Description { get; set; }
}

public sealed class CompleteWorkOrderDto
{
    public int WorkOrderId { get; set; }
    public int WorkFailureReasonId { get; set; }
    public int WorkResolutionResultId { get; set; }
    public string Explanation { get; set; } = string.Empty;
}

public sealed class ChangeWorkOrderLocationDto
{
    public int WorkOrderId { get; set; }
    public int? SiteLocationId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? LocationDescription { get; set; }
}
