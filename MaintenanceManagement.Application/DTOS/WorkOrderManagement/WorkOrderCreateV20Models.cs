using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using MaintenanceManagement.Domain.Enums;
namespace MaintenanceManagement.Application.DTOs.WorkOrderManagement;
public sealed class WorkOrderCreateV20Options {
 public string UnitName { get; set; } = "";
 public int UnitId { get; set; }
 public List<WorkOrderCreateV20Option> Types { get; set; } = new();
 public List<WorkOrderCreateV20Option> SubTypes { get; set; } = new();
 public List<WorkOrderCreateV20Option> Assets { get; set; } = new();
 public List<WorkOrderCreateV20Option> Teams { get; set; } = new();
 public List<WorkOrderCreateV20Option> Locations { get; set; } = new();
}
public sealed class WorkOrderCreateV20Option {
 public int Id { get; set; }
 public int ParentId { get; set; }
 public string Name { get; set; } = "";
 public string? Barcode { get; set; }
 public string? UsingUnitName { get; set; }
 public decimal? Latitude { get; set; }
 public decimal? Longitude { get; set; }
}
public sealed class WorkOrderCreateV20Command {
 // Geriye dönük uyumluluk için bırakıldı; başlık artık iş alt türünden sunucuda oluşturulur.
 public string? Title { get; set; }
 [Required, StringLength(2000, MinimumLength=10)] public string Description { get; set; } = "";
 [Range(1,int.MaxValue)] public int WorkTypeId { get; set; }
 [Range(1,int.MaxValue)] public int WorkSubTypeId { get; set; }
 public int? AssetId { get; set; }
 [Range(1,int.MaxValue)] public int TeamId { get; set; }
 public List<int> AssignedUserIds { get; set; } = new();
 // Forma alınmaz; servis iş emrini her zaman Normal öncelikle başlatır.
 public WorkPriorityEnum Priority { get; set; } = WorkPriorityEnum.Normal;
 public int? SiteLocationId { get; set; }
 [StringLength(500)] public string? LocationDescription { get; set; }
 public decimal? Latitude { get; set; }
 public decimal? Longitude { get; set; }
}
public sealed class WorkOrderMonitorV20Filter {
 public int Page { get; set; } = 1;
 public bool HasNext { get; set; }
 public string Scope { get; set; } = "assigned"; // assigned | unit | children | created
 public string? Search { get; set; }
 public string? Status { get; set; }
}

// V20 takım personeli seçim listesi
public sealed class WorkOrderPersonOption
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
    public bool Assigned { get; set; }
}

// V20 İş Emri İzleme liste satırı
public sealed class WorkOrderSummaryRow
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Team { get; set; } = "";
    public string SubType { get; set; } = "";
    public WorkStatusEnum Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Personnel { get; set; } = "";
 public bool HasAssignment { get; set; }
 public bool IsPlannedMaintenance { get; set; }
 public string? AssetName { get; set; }
 public string? AssetBarcode { get; set; }
}

// V21: Tek merkezî iş emri detay görünümü.
public sealed class WorkOrderV21Detail
{
 // V36: İş emrinin açılır kaynak bilgi kartı için yalnızca görüntüleme alanları.
 public string WorkTypeName { get; set; } = "";
 public string? SourceUnitName { get; set; }
 public string? SourceRequesterName { get; set; }
 public string? SourceDescription { get; set; }
 public string? SourceLocationName { get; set; }
 public string? SourceAssetName { get; set; }
 public string? SourceAssetBarcode { get; set; }
 public string? CreatorName { get; set; }

 public int Id { get; set; }
 public string Number { get; set; } = "";
 public string Title { get; set; } = "";
 public string Description { get; set; } = "";
 public string UnitName { get; set; } = "";
 public string TeamName { get; set; } = "";
 public string SubTypeName { get; set; } = "";
 public string? AssetName { get; set; }
 public string Personnel { get; set; } = "";
 public DateTime CreatedAt { get; set; }
 public WorkStatusEnum Status { get; set; }
 public bool HasAssignment { get; set; }
 public bool CanStart { get; set; }
 public bool CanManage { get; set; }
 public int? PlannedMaintenanceId { get; set; }
 public int? WorkRequestId { get; set; }
 public string? WorkRequestNumber { get; set; }
 public List<WorkOrderV21TimelineRow> Timeline { get; set; } = new();
}
public sealed class WorkOrderV21TimelineRow
{
 public DateTime Date { get; set; }
 public string Title { get; set; } = "";
 public string Description { get; set; } = "";
}
