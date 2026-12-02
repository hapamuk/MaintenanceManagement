using System.ComponentModel.DataAnnotations;
namespace MaintenanceManagement.Application.DTOs.GlobalRoles;
public sealed class GlobalRoleListItem
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}
public sealed class SaveGlobalRoleDto
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Rol adı zorunludur.")]
    [StringLength(200, MinimumLength=2)]
    public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = false;
}
