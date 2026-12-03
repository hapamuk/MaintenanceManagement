using System;
using System.Collections.Generic;

namespace MaintenanceManagement.Application.DTOs.WorkRequests;

public sealed class WorkRequestMonitorFilter
{
    public string Scope { get; set; } = "mine"; // mine | unit | children
    public string? Search { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
public sealed class WorkRequestMonitorRow
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string RequesterUnit { get; set; } = "";
    public string ResponsibleUnit { get; set; } = "";
    public string WorkType { get; set; } = "";
    public string WorkSubType { get; set; } = "";
    public string Location { get; set; } = "Belirtilmedi";
    public string? Asset { get; set; }
    public string? Barcode { get; set; }
    public string? WorkOrderNumber { get; set; }
    public bool CanEvaluate { get; set; }
    public string Status { get; set; } = "";
    public DateTime RequestedAt { get; set; }
}
public sealed class WorkRequestMonitorPage
{
    public WorkRequestMonitorFilter Filter { get; set; } = new();
    public string UnitName { get; set; } = "";
    public int Total { get; set; }
    public int ScopeTotal { get; set; }
    public int NewCount { get; set; }
    public int ConvertedCount { get; set; }
    public int ClosedCount { get; set; }
    public int TotalPages { get; set; }
    public List<WorkRequestMonitorRow> Items { get; set; } = new();
}
public sealed class WorkRequestMonitorAttachment
{
    public string StoredName { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
}
public sealed class WorkRequestMonitorEvent
{
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime Date { get; set; }
}
public sealed class WorkRequestMonitorDetails
{
    public WorkRequestMonitorRow Request { get; set; } = new();
    public string RequesterName { get; set; } = "";
    public bool IsOwner { get; set; }
    public bool CanEvaluate { get; set; }
    public string Description { get; set; } = "";
    public DateTime? SubmittedAt { get; set; }
    public List<WorkRequestMonitorAttachment> Attachments { get; set; } = new();
    public int? WorkOrderId { get; set; }
    public List<WorkRequestMonitorEvent> Timeline { get; set; } = new();
}
