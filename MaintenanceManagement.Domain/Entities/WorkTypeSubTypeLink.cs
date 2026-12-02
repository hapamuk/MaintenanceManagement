namespace MaintenanceManagement.Domain.Entities;

// Ek ilişki: WorkSubType.WorkTypeId ana ilişkisi kesinlikle değiştirilmez.
public sealed class WorkTypeSubTypeLink
{
    public int Id { get; set; }
    public int WorkTypeId { get; set; }
    public int WorkSubTypeId { get; set; }
    public bool IsActive { get; set; } = true;
    public WorkType WorkType { get; set; } = null!;
    public WorkSubType WorkSubType { get; set; } = null!;
}
