using System;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Domain.Entities;

// Çalışma süreleri kişi bazında saklanır; geçmiş saat kayıtlarının üzerine yazılmaz.
public sealed class WorkOrderLaborEntry : BaseEntity
{
    public int WorkOrderId { get; set; }
    public int TeamMemberId { get; set; }
    public int RecordedByUserId { get; set; }
    [Range(1, 1440)] public int Minutes { get; set; }
    public DateTime WorkedAt { get; set; } = DateTime.UtcNow;
    [StringLength(500)] public string? Note { get; set; }
}

// Bir iş emrinde birden fazla demirbaşa bakım yapılabilir; zimmet/konum değişmez.
public sealed class WorkOrderAssetWork : BaseEntity
{
    public int WorkOrderId { get; set; }
    public int AssetId { get; set; }
    public int RecordedByUserId { get; set; }
    public DateTime WorkedAt { get; set; } = DateTime.UtcNow;
    [StringLength(1000)] public string? Description { get; set; }
}

public sealed class WorkOrderDiagnosis : BaseEntity
{
    public int WorkOrderId { get; set; }
    public int WorkFailureReasonId { get; set; }
    public int WorkResolutionResultId { get; set; }
    public int RecordedByUserId { get; set; }
    [Required, StringLength(2000)] public string Explanation { get; set; } = string.Empty;
}

// V31: İş emri onaylanıncaya kadar stoktan düşmeden ayrılan miktar.
// İptal edilmiş/tamamlanmış iş emirlerinin rezervasyonları aktif stoğu bloke etmez.
public sealed class WorkOrderMaterialReservation : BaseEntity
{
    public int WorkOrderId { get; set; }
    public int WarehouseId { get; set; }
    public int MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public int ReservedByUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime ReservedAt { get; set; } = DateTime.UtcNow;
    public WorkOrder WorkOrder { get; set; } = null!;
    public Warehouse Warehouse { get; set; } = null!;
    public Material Material { get; set; } = null!;
}
