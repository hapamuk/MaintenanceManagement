namespace MaintenanceManagement.Domain.Entities;

/// <summary>
/// İş alt türü için kurumsal rolün hangi işlem kapsamına dahil olduğunu belirtir.
/// Scope: 1 = iş talebi oluşturabilir, 2 = iş emrini yürütebilir.
/// RolePermission değildir: ekran/eylem yetkileri ayrıca kontrol edilir.
/// </summary>
public sealed class WorkSubTypeRoleScope
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int RoleId { get; set; }
    public int Scope { get; set; }
    public bool IsActive { get; set; } = true;
    public WorkSubType WorkSubType { get; set; } = null!;
    public Role Role { get; set; } = null!;
}
