using MaintenanceManagement.Application.DTOs.TeamManagement;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
[Route("Admin/[controller]/[action]")]
public sealed class TeamController : Controller
{
    private readonly ITeamManagementService _service;
    public TeamController(ITeamManagementService service) => _service = service;

    [HttpGet]
    public IActionResult Index(int? unitId = null, int? teamId = null)
    {
        ViewBag.UnitId = unitId;
        ViewBag.TeamId = teamId;
        return View();
    }
    [HttpGet] public IActionResult Create(int? unitId = null) => RedirectToAction(nameof(Index), new { unitId, create = 1 });
    [HttpGet] public IActionResult Members(int? teamId = null) => RedirectToAction(nameof(Index), new { teamId });

    [HttpGet]
    public async Task<IActionResult> Snapshot(CancellationToken ct) => Json(await _service.GetSnapshotAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Persons(int teamId, CancellationToken ct)
        => Json(await _service.GetPersonsAsync(teamId, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Save([FromBody] SaveTeamCommand cmd, CancellationToken ct)
        => Run(async () => new { id = await _service.SaveTeamAsync(cmd, ct) });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Status([FromBody] TeamStatusCommand cmd, CancellationToken ct)
        => Run(async () => { await _service.SetStatusAsync(cmd, ct); return new { ok = true }; });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddMember([FromBody] TeamMemberCommand cmd, CancellationToken ct)
        => Run(async () => { await _service.AddMemberAsync(cmd, ct); return new { ok = true }; });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveMember([FromBody] TeamMemberCommand cmd, CancellationToken ct)
        => Run(async () => { await _service.RemoveMemberAsync(cmd, ct); return new { ok = true }; });

    private async Task<IActionResult> Run<T>(Func<Task<T>> operation)
    {
        try { return Json(await operation()); }
        catch (ValidationException ex) { return BadRequest(new { error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
