using System;
namespace MaintenanceManagement.Domain.Entities;

// Yeni ve bağımsız değerlendirme günlüğü. Rol/yetki tasarımı daha sonra eklenecek.
public sealed class WorkRequestReviewLog
{
    public int Id { get; set; }
    public int WorkRequestId { get; set; }
    public int PerformedByUserId { get; set; }
    public string Action { get; set; } = string.Empty; // NoteAdded / Cancelled
    public string? Note { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}
