namespace MaintenanceManagement.Application.DTOs.WorkParameters;

public sealed class WorkAccessRoleRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public sealed class WorkAccessRoleScopeRow
{
    public int RoleId { get; set; }
    public int Scope { get; set; }
}

public sealed class WorkAccessOrgVm
{
    public WorkParameterIndexVm Parameters { get; set; } = new();
    public int SelectedUnitId { get; set; }
}

public sealed class WorkAccessRolesVm
{
    public WorkParameterIndexVm Parameters { get; set; } = new();
    public int SelectedSubTypeId { get; set; }
    public List<WorkAccessRoleRow> Roles { get; set; } = new();
    public List<WorkAccessRoleScopeRow> ActiveScopes { get; set; } = new();
}

// V8 - Rol merkezli seçim; mevcut DTO'lar korunur.
public sealed class WorkAccessRoleCentricVm
{
    public WorkParameterIndexVm Parameters { get; set; } = new();
    public int SelectedRoleId { get; set; }
    public List<WorkAccessRoleRow> Roles { get; set; } = new();
    public List<WorkAccessSubTypeRow> SubTypes { get; set; } = new();
    public List<WorkAccessSubTypeScopeRow> ActiveScopes { get; set; } = new();
}

public sealed class WorkAccessSubTypeRow
{
    public int Id { get; set; }
    public int WorkTypeId { get; set; }
    public string WorkTypeName { get; set; } = string.Empty;
    public string SubTypeName { get; set; } = string.Empty;
}

public sealed class WorkAccessSubTypeScopeRow
{
    public int WorkSubTypeId { get; set; }
    public int Scope { get; set; }
}
