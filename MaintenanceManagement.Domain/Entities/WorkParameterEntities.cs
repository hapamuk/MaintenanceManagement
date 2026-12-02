using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Domain.Entities;

// Mevcut WorkType, WorkSubType ve Unit modellerine dokunulmaz.
public class WorkSubTypeUnitRoute
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    public int UnitId { get; set; }
    public bool IsActive { get; set; } = true;
    // Standart personelin talebi otomatik olarak bu birime düşer.
    public bool IsDefaultForRequests { get; set; }
    public WorkSubType WorkSubType { get; set; } = null!;
    public Unit Unit { get; set; } = null!;
}

public class WorkFailureReason
{
    public int Id { get; set; }
    public int WorkSubTypeId { get; set; }
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public WorkSubType WorkSubType { get; set; } = null!;
    public ICollection<WorkResolutionResult> Results { get; set; } = new List<WorkResolutionResult>();
}

public class WorkResolutionResult
{
    public int Id { get; set; }
    public int WorkFailureReasonId { get; set; }
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public WorkFailureReason FailureReason { get; set; } = null!;
}
