using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.WorkParameters;

public sealed class AddWorkTypeDto
{
    [Required(ErrorMessage = "İş türü adı zorunludur."), StringLength(150)]
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = false;
}
public sealed class AddWorkSubTypeDto
{
    [Range(1, int.MaxValue)] public int WorkTypeId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = false;
}
public sealed class AddWorkSubTypeRouteDto
{
    [Range(1, int.MaxValue)] public int WorkSubTypeId { get; set; }
    [Range(1, int.MaxValue)] public int UnitId { get; set; }
    public bool IsActive { get; set; } = false; // Başlangıçta pasif
}
public sealed class AddFailureReasonDto
{
    [Range(1, int.MaxValue)] public int WorkSubTypeId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = false;
}
public sealed class AddResolutionResultDto
{
    [Range(1, int.MaxValue)] public int WorkFailureReasonId { get; set; }
    [Required, StringLength(200)] public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = false;
}

public sealed class SelectRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public bool IsActive { get; set; }
}
public sealed class RouteRow
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int UnitId { get; set; }
    public string SubTypeName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public bool IsDefaultForRequests { get; set; }
    public bool IsActive { get; set; }
}
public sealed class ReasonRow
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public string SubTypeName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
public sealed class ResultRow
{
    public int Id { get; set; }
    public int ReasonId { get; set; }
    public string ReasonName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
public sealed class WorkParameterIndexVm
{
    public List<SelectRow> WorkTypes { get; set; } = new();
    public List<SelectRow> WorkSubTypes { get; set; } = new();
    public List<SelectRow> Units { get; set; } = new();
    public List<RouteRow> Routes { get; set; } = new();
    public List<ReasonRow> Reasons { get; set; } = new();
    public List<ResultRow> Results { get; set; } = new();
    public List<RoleOptionRow> Roles { get; set; } = new();
    public List<WorkPermissionRow> Permissions { get; set; } = new();
    public List<WorkSubTypeRoleRow> RoleAssignments { get; set; } = new();
}

// Bir iş alt türü için mevcut organizasyon rolüne işlem izni tanımlama.
public sealed class AddWorkSubTypeRoleDto
{
    [Range(1, int.MaxValue)] public int WorkSubTypeId { get; set; }
    [Range(1, int.MaxValue)] public int UnitId { get; set; }
    [Range(1, int.MaxValue)] public int RoleId { get; set; }
    [Range(1, int.MaxValue)] public int PermissionId { get; set; }
    public bool IsActive { get; set; } = false;
}
public sealed class RoleOptionRow
{
    public int Id { get; set; }
    public int UnitId { get; set; }
    public string Name { get; set; } = string.Empty;
}
public sealed class WorkPermissionRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
public sealed class WorkSubTypeRoleRow
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int UnitId { get; set; }
    public int RoleId { get; set; }
    public int PermissionId { get; set; }
    public string SubTypeName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string PermissionName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

// V4 - Tek kayıtta çoklu organizasyon seçimi.
public sealed class AddWorkSubTypeRoutesDto
{
    [Range(1, int.MaxValue)] public int WorkSubTypeId { get; set; }
    [MinLength(1, ErrorMessage = "En az bir organizasyon seçiniz.")]
    public List<int> UnitIds { get; set; } = new();
    public bool IsActive { get; set; } = false;
}

// V4 - Parametre adlarının düzenlenmesi.
public sealed class RenameWorkParameterDto
{
    [Required] public string Kind { get; set; } = string.Empty;
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required, StringLength(200)] public string Name { get; set; } = string.Empty;
    public int TypeId { get; set; }
    public int SubTypeId { get; set; }
    public int ReasonId { get; set; }
}
