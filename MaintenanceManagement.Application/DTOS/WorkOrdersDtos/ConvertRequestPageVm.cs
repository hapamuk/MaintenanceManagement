using System.Collections.Generic;

namespace MaintenanceManagement.Application.DTOs.WorkOrders;

public sealed class ConvertRequestPageVm
{
    public int WorkRequestId { get; set; }
    public string RequestNumber { get; set; } = "";
    public string WorkSubType { get; set; } = "";
    public string ResponsibleUnit { get; set; } = "";
    public List<WorkflowTeamOption> Teams { get; set; } = new();
    public List<WorkflowMemberOption> Members { get; set; } = new();
}
public sealed class WorkflowTeamOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class WorkflowMemberOption
{
    public int TeamId { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
}
