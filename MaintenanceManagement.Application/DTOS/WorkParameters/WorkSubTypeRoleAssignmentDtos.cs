using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.WorkParameters;

public sealed class SaveWorkRoleAssignmentsDto
{
    [Range(1, int.MaxValue, ErrorMessage = "İş alt türünü seçiniz.")]
    public int WorkSubTypeId { get; set; }
    [MinLength(1, ErrorMessage = "En az bir rol seçiniz.")]
    public List<int> RoleIds { get; set; } = new();
}
public sealed class SavedWorkRoleAssignmentRow
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int RoleId { get; set; }
    public string WorkTypeName { get; set; } = "";
    public string SubTypeName { get; set; } = "";
    public string RoleName { get; set; } = "";
    public bool IsActive { get; set; }
}
public sealed class GlobalRoleOptionRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
}
public sealed class WorkRolePageVm
{
    public WorkParameterIndexVm Parameters { get; set; } = new();
    public List<GlobalRoleOptionRow> Roles { get; set; } = new();
    public List<SavedWorkRoleAssignmentRow> SavedAssignments { get; set; } = new();
    public int SelectedSubTypeId { get; set; }
}
