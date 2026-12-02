namespace MaintenanceManagement.Domain.Entities;

/// <summary>Bir arıza sebebinin birden çok iş alt türünde kullanılabilmesini sağlar.</summary>
public sealed class WorkSubTypeFailureReasonLink
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int WorkFailureReasonId { get; set; }
    public bool IsActive { get; set; } = true;
}
