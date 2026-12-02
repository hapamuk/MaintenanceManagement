namespace MaintenanceManagement.Application.DTOS.WorkTypeCatalogDtos;

public sealed class WorkTypeSubTypePoolVm
{
    public int SelectedWorkTypeId { get; set; }
    public List<WorkTypeCatalogRow> Types { get; set; } = new();
    public List<WorkSubTypeCatalogRow> Available { get; set; } = new();
    public List<WorkSubTypeCatalogRow> Assigned { get; set; } = new();
}
public sealed class WorkTypeCatalogRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}
public sealed class WorkSubTypeCatalogRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string OriginalTypeName { get; set; } = "";
    public bool IsPrimary { get; set; }
}
