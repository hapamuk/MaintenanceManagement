namespace MaintenanceManagement.Domain.Entities;

/// <summary>
/// Organizasyona ait mevcut bir rolün hangi iş alt türüne bağlandığını tutar.
/// İzin ataması yapmaz; PermissionId bulunmaz.
/// </summary>
public sealed class WorkSubTypeRoleAssignment
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int RoleId { get; set; }
    public bool IsActive { get; set; } = true;
    public WorkSubType WorkSubType { get; set; } = null!;
    public Role Role { get; set; } = null!;
}
