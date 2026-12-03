using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
namespace MaintenanceManagement.Application.DTOs.WorkRequests;

public sealed class WorkRequestReviewCommand
{
    [Range(1,int.MaxValue)] public int RequestId { get; set; }
    [StringLength(1500)] public string? Note { get; set; }
}
public sealed class WorkRequestReviewLogRow
{
    public int Id { get; set; }
    public string Action { get; set; } = "";
    public string? Note { get; set; }
    public string Actor { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; }
}
