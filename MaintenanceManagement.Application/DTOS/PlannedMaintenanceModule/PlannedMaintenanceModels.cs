using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.PlannedMaintenanceModule;

public sealed class MaintenanceOption
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public string Name { get; set; } = "";
}

public sealed class MaintenanceCreatePage
{
    public string UnitName { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public List<MaintenanceOption> Types { get; set; } = new();
    public List<MaintenanceOption> SubTypes { get; set; } = new();
    public List<MaintenanceOption> AssetCategories { get; set; } = new();
    public MaintenanceCreateCommand Input { get; set; } = new();
}

// Kolon bazlı filtreler ayrı ayrı SQL WHERE şartlarına dönüştürülür.
public sealed class MaintenanceAssetFilter
{
    public string? Code { get; set; }
    public string? AssetName { get; set; }
    public int? CategoryId { get; set; }
    public string? UsingUnit { get; set; }
    public string? Custodian { get; set; }
    public string? Barcode { get; set; }
    public int Page { get; set; } = 1;
}

public sealed class MaintenanceAssetRow
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string UsingUnit { get; set; } = "";
    public string Custodian { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string ResponsibleUnit { get; set; } = "";
    public string Status { get; set; } = "Aktif";
}

public sealed class MaintenanceAssetPage
{
    public List<MaintenanceAssetRow> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public sealed class MaintenanceCreateCommand
{
    [Required, MinLength(1), MaxLength(100)]
    public List<int> AssetIds { get; set; } = new();
    [Range(1, int.MaxValue)] public int WorkTypeId { get; set; }
    [Range(1, int.MaxValue)] public int WorkSubTypeId { get; set; }
    [Range(1, 3650)] public int PeriodCount { get; set; }
    [Required] public string PeriodUnit { get; set; } = "";
    [DataType(DataType.Date)] public DateTime ReferenceDate { get; set; } = DateTime.Today;
    public bool IsPreviousMaintenanceDate { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
}

public sealed class MaintenanceListFilter
{
    // Eski sayfa linkleri / Search parametresiyle geriye dönük uyumluluk.
    public string? Search { get; set; }
    // Her sütunun ayrı SQL filtre koşulu vardır; tümü aynı anda uygulanabilir.
    public string? Code { get; set; }
    public string? AssetName { get; set; }
    public int? CategoryId { get; set; }
    public string? UsingUnit { get; set; }
    public string? Custodian { get; set; }
    public string? Barcode { get; set; }
    public string? SubType { get; set; }
    public string? WorkUnit { get; set; }
    public string? PeriodUnit { get; set; }
    public DateTime? LastMaintenanceFrom { get; set; }
    public DateTime? NextMaintenanceUntil { get; set; }
    public string? WorkOrderNumber { get; set; }
    public string Status { get; set; } = "all";
    public int Page { get; set; } = 1;
}

public sealed class MaintenancePlanRow
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public int WorkUnitId { get; set; }
    public string AssetName { get; set; } = "";
    public string AssetCode { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Category { get; set; } = "";
    public string UsingUnit { get; set; } = "";
    public string Custodian { get; set; } = "";
    public string AssetUnit { get; set; } = "";
    public string WorkUnit { get; set; } = "";
    public string SubType { get; set; } = "";
    public int PeriodCount { get; set; }
    public string PeriodUnit { get; set; } = "Day";
    public DateTime AnchorDate { get; set; }
    public DateTime? LastMaintenanceDate { get; set; }
    public DateTime NextMaintenanceDate { get; set; }
    public bool IsActive { get; set; }
    public bool HasOpenOrder { get; set; }
    public string? LatestWorkOrderNumber { get; set; }
    public int? LatestWorkOrderId { get; set; }
}

public sealed class MaintenanceListPage
{
    public int CurrentUnitId { get; set; }
    public string CurrentUnitName { get; set; } = "";
    public string DepartmentName { get; set; } = "";
    public List<MaintenancePlanRow> Items { get; set; } = new();
    public List<MaintenanceOption> AssetCategories { get; set; } = new();
    public int Page { get; set; }
    public int PageCount { get; set; }
    public int TotalCount { get; set; }
    public int ActiveCount { get; set; }
    public int OverdueCount { get; set; }
    public int UpcomingCount { get; set; }
    public MaintenanceListFilter Filter { get; set; } = new();
}

public sealed class MaintenanceEditCommand
{
    public int Id { get; set; }
    [Range(1,3650)] public int PeriodCount { get; set; }
    [Required] public string PeriodUnit { get; set; } = "Month";
    public bool IsActive { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
}

public sealed class MaintenanceEditPage
{
    public MaintenancePlanRow Plan { get; set; } = new();
    public MaintenanceEditCommand Input { get; set; } = new();
    public string? Description { get; set; }
}

public sealed class MaintenanceHistoryRow
{
    public DateTime CompletedAt { get; set; }
    public string SubType { get; set; } = "";
    public string WorkUnit { get; set; } = "";
    public int WorkOrderId { get; set; }
    public string WorkOrderNumber { get; set; } = "";
    public string ApprovedBy { get; set; } = "";
}
public sealed class MaintenanceHistoryPage
{
    public List<MaintenancePlanRow> Plans { get; set; } = new();
    public List<MaintenanceHistoryRow> Completed { get; set; } = new();
    // Özet kartları sayfalama / Take(100) limitinden etkilenmemelidir.
    public int ActivePlanCount { get; set; }
    public int CompletedCount { get; set; }
}
