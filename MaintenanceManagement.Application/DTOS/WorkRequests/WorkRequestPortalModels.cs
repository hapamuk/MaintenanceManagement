using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.WorkRequests;

public sealed class PortalOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    // Demirbaş listesinde aynı adlı varlıkları ayırmak için kullanılır.
    public string? Barcode { get; set; }
    public int ParentId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}

public sealed class PortalOptions
{
    public List<PortalOption> Units { get; set; } = new();
    public List<PortalOption> Types { get; set; } = new();
    public List<PortalOption> SubTypes { get; set; } = new();
    public List<PortalOption> Assets { get; set; } = new();
    public List<PortalOption> Locations { get; set; } = new();
    public List<PortalPair> Routes { get; set; } = new();
    // V10: İş türü / alt tür aktif eşleştirmeleri
    public List<PortalPair> TypeSubTypeLinks { get; set; } = new();
    public List<PortalRouteTriple> EligibleTriples { get; set; } = new();
    public List<PortalPair> RequestScopes { get; set; } = new();
}
public sealed class PortalRouteTriple { public int UnitId { get; set; } public int TypeId { get; set; } public int SubTypeId { get; set; } }

public sealed class PortalPair { public int LeftId { get; set; } public int RightId { get; set; } }

public sealed class CreatePortalRequest
{
    [Range(1,int.MaxValue,ErrorMessage="Organizasyon seçiniz.")]
    public int ResponsibleUnitId { get; set; }
    [Range(1,int.MaxValue,ErrorMessage="İş türü seçiniz.")]
    public int WorkTypeId { get; set; }
    [Range(1,int.MaxValue,ErrorMessage="İş alt türü seçiniz.")]
    public int WorkSubTypeId { get; set; }
    public int? AssetId { get; set; }
    public int? SiteLocationId { get; set; }
    // Talep başlığı seçilen iş alt türünden sunucuda otomatik oluşturulur.
    public string Title { get; set; } = "";
    [Required, StringLength(4000,MinimumLength=10)]
    public string Description { get; set; } = "";
    // Serbest konum: kayıtlı SiteLocationId ile aynı anda gönderilmez.
    [Range(-90, 90)]
    public decimal? Latitude { get; set; }
    [Range(-180, 180)]
    public decimal? Longitude { get; set; }
    [StringLength(500)]
    public string? LocationDescription { get; set; }
    public bool SaveAsDraft { get; set; }
}
public sealed class PortalRequestRow
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    public string UnitName { get; set; } = "";
    public string SubTypeName { get; set; } = "";
    public string TypeName { get; set; } = "";
    public bool IsSubmitted { get; set; }
    public string Status { get; set; } = "";
    public DateTime Date { get; set; }
}
public sealed class PortalRequestDetails
{
    public PortalRequestRow Item { get; set; } = new();
    public string Description { get; set; } = "";
    public string RequesterName { get; set; } = "";
    public string? AssetName { get; set; }
    public string? LocationName { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? LocationDescription { get; set; }
    public int OwnerId { get; set; }
    public int UnitId { get; set; }
    public int SubTypeId { get; set; }
    public List<PortalEventRow> Timeline { get; set; } = new();
}
public sealed class PortalEventRow
{
    public string Label { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime Date { get; set; }
}

// Görünüm katmanında ve farklı talep listelerinde ortak Türkçe durum eşlemesi.
// WorkRequestStatusEnum değiştirilmez; gönderilip gönderilmediği SubmittedAt ile ayırt edilir.
public static class PortalRequestStatusDisplay
{
    public static string Label(string? status, bool submitted) => status switch
    {
        "Draft" => submitted ? "Yeni" : "Gönderilmedi",
        "ConvertedToWorkOrder" => "İş Emrine Dönüştürüldü",
        "Rejected" => "Reddedildi",
        "Cancelled" => "İptal Edildi",
        null or "" => "Belirtilmedi",
        _ => status
    };

    public static string CssClass(string? status, bool submitted) => status switch
    {
        "Draft" => submitted ? "wrp-status-new" : "wrp-status-pending",
        "ConvertedToWorkOrder" => "wrp-status-converted",
        "Rejected" or "Cancelled" => "wrp-status-cancelled",
        _ => "wrp-status-pending"
    };
}
