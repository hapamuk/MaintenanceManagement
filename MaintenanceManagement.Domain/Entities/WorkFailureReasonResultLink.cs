namespace MaintenanceManagement.Domain.Entities;

/// <summary>Bir arıza sonucunun birden çok arıza sebebiyle eşleştirilmesini sağlar.</summary>
public sealed class WorkFailureReasonResultLink
{
    public int Id { get; set; }
    public int WorkFailureReasonId { get; set; }
    public int WorkResolutionResultId { get; set; }
    public bool IsActive { get; set; } = true;
}
