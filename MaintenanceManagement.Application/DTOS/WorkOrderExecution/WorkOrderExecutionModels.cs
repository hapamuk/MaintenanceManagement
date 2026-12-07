using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.WorkOrderExecution;

public sealed class ExecutionOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int? ParentId { get; set; }
}
public sealed class ExecutionLaborRow
{
    public int Id { get; set; }
    public bool CanManage { get; set; }
    public int TeamMemberId { get; set; }
    public string Person { get; set; } = "";
    public int Minutes { get; set; }
    public DateTime Date { get; set; }
    public string? Note { get; set; }
}
public sealed class ExecutionAssetRow
{
    public int AssetId { get; set; }
    public string Asset { get; set; } = "";
    public string? Description { get; set; }
}
public sealed class ExecutionMaterialRow
{
    public string Material { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public decimal Quantity { get; set; }
    public string? Reference { get; set; }
}
public sealed class ExecutionReservedMaterialRow
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public int MaterialId { get; set; }
    public string Warehouse { get; set; } = "";
    public string Material { get; set; } = "";
    public decimal Quantity { get; set; }
    public bool CanChange { get; set; }
}
public sealed class ExecutionFileRow
{
    public bool CanDelete { get; set; }
    public int Id { get; set; }
    public string FileName { get; set; } = "";
    public long Size { get; set; }
}
public sealed class WorkOrderExecutionVm
{
    public int WorkOrderId { get; set; }
    public bool CanEdit { get; set; }
    public bool CanApprove { get; set; }
    public bool IsReturned { get; set; }
    public bool CanView { get; set; }
    public int? SelectedReasonId { get; set; }
    public int? SelectedResultId { get; set; }
    public string? ReasonName { get; set; }
    public string? ResultName { get; set; }
    public string? Explanation { get; set; }
    public List<ExecutionOption> AssignedMembers { get; set; } = new();
    public List<ExecutionOption> Warehouses { get; set; } = new();
    public List<ExecutionOption> Assets { get; set; } = new();
    public List<ExecutionOption> Reasons { get; set; } = new();
    public List<ExecutionOption> Results { get; set; } = new();
    public List<ExecutionLaborRow> Labor { get; set; } = new();
    public List<ExecutionAssetRow> AssetWorks { get; set; } = new();
    public List<ExecutionMaterialRow> Materials { get; set; } = new();
    public List<ExecutionReservedMaterialRow> ReservedMaterials { get; set; } = new();
    public int? DefaultAssetId { get; set; }
    public List<ExecutionFileRow> Files { get; set; } = new();
}
public sealed class LaborEntryCommand
{
    [Range(1,int.MaxValue)] public int WorkOrderId { get; set; }
    [Range(1,int.MaxValue)] public int TeamMemberId { get; set; }
    [Range(typeof(decimal),"0.01","24",ParseLimitsInInvariantCulture=true)] public decimal Hours { get; set; }
    [StringLength(500)] public string? Note { get; set; }
}
public sealed class AssetWorkCommand
{
    [Range(1,int.MaxValue)] public int WorkOrderId { get; set; }
    [Range(1,int.MaxValue)] public int AssetId { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
}
public sealed class DiagnosisCommand
{
    [Range(1,int.MaxValue)] public int WorkOrderId { get; set; }
    [Range(1,int.MaxValue)] public int ReasonId { get; set; }
    [Range(1,int.MaxValue)] public int ResultId { get; set; }
    [Required,StringLength(2000,MinimumLength=10)] public string Explanation { get; set; } = "";
}

// Birden çok personelin saatini tek Sonraki işlemiyle kaydetme modeli.
public sealed class ExecutionLaborInput
{
    public int TeamMemberId { get; set; }
    public bool Selected { get; set; }
    public decimal Hours { get; set; }
}
public sealed class LaborBatchCommand
{
    [Range(1,int.MaxValue)] public int WorkOrderId { get; set; }
    public List<ExecutionLaborInput> Rows { get; set; } = new();
}
