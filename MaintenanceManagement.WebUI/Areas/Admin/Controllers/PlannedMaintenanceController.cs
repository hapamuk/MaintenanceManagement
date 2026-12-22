using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.PlannedMaintenanceModule;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class PlannedMaintenanceController : Controller
{
    private readonly IPlannedMaintenanceModuleService _service;
    public PlannedMaintenanceController(IPlannedMaintenanceModuleService service) => _service = service;
    private int ActorId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var value)
        && value > 0 ? value : throw new UnauthorizedAccessException("Oturum kullanıcı kimliği bulunamadı.");

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        try { return View(await _service.CreateOptionsAsync(ActorId, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> FindAssets([FromQuery] MaintenanceAssetFilter filter, CancellationToken ct)
    {
        try { return Json(await _service.FindAssetsAsync(ActorId, filter, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MaintenanceCreateCommand input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var count = await _service.CreateAsync(ActorId, input, ct);
                TempData["SuccessMessage"] = $"{count} demirbaş için planlı bakım oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (Exception ex) when (ex is ValidationException or InvalidOperationException or ArgumentException)
            { ModelState.AddModelError("", ex.Message); }
        }
        try
        {
            var model = await _service.CreateOptionsAsync(ActorId, ct);
            model.Input = input;
            return View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] MaintenanceListFilter filter, CancellationToken ct)
    {
        try { return View(await _service.ListAsync(ActorId, filter, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        try
        {
            var model = await _service.EditOptionsAsync(ActorId, id, ct);
            return model == null ? NotFound() : View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(MaintenanceEditCommand input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _service.UpdateAsync(ActorId, input, ct);
                TempData["SuccessMessage"] = "Bakım planı güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (Exception ex) when (ex is ValidationException or InvalidOperationException or ArgumentException)
            { ModelState.AddModelError("", ex.Message); }
        }
        try
        {
            var model = await _service.EditOptionsAsync(ActorId, input.Id, ct);
            if (model == null) return NotFound();
            model.Input = input;
            return View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
