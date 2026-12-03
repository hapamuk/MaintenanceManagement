using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOs.TeamManagement;

public sealed class TeamUnitRow
{
    public int Id { get; set; }
    public int? ParentUnitId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int TeamCount { get; set; }
}
public sealed class TeamRow
{
    public int Id { get; set; }
    public int UnitId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int MemberCount { get; set; }
    public int OpenWorkOrderCount { get; set; }
}
public sealed class TeamPersonRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool HasSystemAccess { get; set; }
    public bool InTeam { get; set; }
    public int? TeamMemberId { get; set; }
}
public sealed class TeamManagementSnapshot
{
    public List<TeamUnitRow> Units { get; set; } = new();
    public List<TeamRow> Teams { get; set; } = new();
}
public sealed class SaveTeamCommand
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int UnitId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(50)] public string Code { get; set; } = ""; // Yeni kayıtta sunucu tarafından atanır
    [StringLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}
public sealed class TeamMemberCommand
{
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    [Range(1, int.MaxValue)] public int UserId { get; set; }
}
public sealed class TeamStatusCommand
{
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    public bool IsActive { get; set; }
}
