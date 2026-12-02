namespace MaintenanceManagement.Domain.Entities;

// İş talebine özel serbest konum. Demirbaş Yeri Tanıtımı'na yeni yer eklemez.
public sealed class WorkRequestGeoPoint
{
    public int Id { get; set; }
    public int WorkRequestId { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string? Description { get; set; }
    public WorkRequest WorkRequest { get; set; } = null!;
}
