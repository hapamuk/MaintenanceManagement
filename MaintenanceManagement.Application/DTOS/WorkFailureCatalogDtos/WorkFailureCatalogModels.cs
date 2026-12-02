namespace MaintenanceManagement.Application.DTOS.WorkFailureCatalogDtos;

public sealed class CatalogOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class CatalogEntry
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Origin { get; set; } = "";
    public bool IsActive { get; set; }
    public bool Assigned { get; set; }
}

public sealed class FailureReasonsPoolVm
{
    public int SelectedSubTypeId { get; set; }
    public List<CatalogOption> SubTypes { get; set; } = new();
    public List<CatalogEntry> Causes { get; set; } = new();
}

public sealed class FailureResultsPoolVm
{
    public int SelectedReasonId { get; set; }
    public List<CatalogOption> Reasons { get; set; } = new();
    public List<CatalogEntry> Results { get; set; } = new();
}
