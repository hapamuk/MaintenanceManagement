using MaintenanceManagement.Application.DTOs.GlobalRoles;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize] // Canlıya almadan önce kurumsal rol yönetimi policy'si uygulanmalıdır.
public sealed class GlobalRolesController : Controller
{
    private readonly IGlobalRoleService _roles;
    public GlobalRolesController(IGlobalRoleService roles) => _roles = roles;

    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(await _roles.ListAsync(ct));
    [HttpGet] public IActionResult Create() => View("Form", new SaveGlobalRoleDto());
    [HttpGet] public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var item = await _roles.FindAsync(id, ct);
        if(item == null) return NotFound();
        return View("Form", new SaveGlobalRoleDto { Id=item.Id, Name=item.Name, Description=item.Description, IsActive=item.IsActive });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SaveGlobalRoleDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Form", dto);
        try
        {
            if(dto.Id == 0) await _roles.CreateAsync(dto, ct); else await _roles.UpdateAsync(dto, ct);
            TempData["Success"] = "Rol kaydı başarıyla kaydedildi.";
            return RedirectToAction(nameof(Index));
        }
        catch(InvalidOperationException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", dto);
        }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(int id, bool active, CancellationToken ct)
    {
        try {await _roles.SetActiveAsync(id, active, ct); TempData["Success"] = "Rol durumu güncellendi.";}
        catch(InvalidOperationException ex){TempData["Error"] = ex.Message;}
        return RedirectToAction(nameof(Index));
    }
}
