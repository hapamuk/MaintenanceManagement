using MaintenanceManagement.Application.DTOS.RoleDtos;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    public class RoleController : Controller
    {
        private readonly IRoleService _roleService;
        private readonly ILogger<RoleController> _logger;

        public RoleController(IRoleService roleService, ILogger<RoleController> logger)
        {
            _roleService = roleService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken ct) =>
            View(await _roleService.GetAllAsync(ct));

        [HttpGet]
        public async Task<IActionResult> Details(int id, CancellationToken ct)
        {
            if (id <= 0) return BadRequest();
            var role = await _roleService.GetByIdAsync(id, ct);
            return role == null ? NotFound() : View(role);
        }

        [HttpGet]
        public IActionResult Create() => View(new CreateRoleDto());

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateRoleDto model, CancellationToken ct)
        {
            // Hiçbir zaman formdan gelen Code / UnitId kullanılmaz.
            model.Code = null;
            model.UnitId = null;
            ModelState.Remove(nameof(model.Code));
            ModelState.Remove(nameof(model.UnitId));
            if (!ModelState.IsValid) return View(model);
            try
            {
                var id = await _roleService.CreateAsync(model, ct);
                TempData["Success"] = "Rol başarıyla oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken ct)
        {
            if (id <= 0) return BadRequest();
            var role = await _roleService.GetByIdAsync(id, ct);
            if (role == null) return NotFound();
            return View(new UpdateRoleDto
            {
                Id = role.Id,
                Name = role.Name,
                Code = role.Code,
                Description = role.Description,
                IsActive = role.IsActive
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, UpdateRoleDto model, CancellationToken ct)
        {
            if (id <= 0 || id != model.Id) return BadRequest();
            model.Code = null;
            model.UnitId = null;
            ModelState.Remove(nameof(model.Code));
            ModelState.Remove(nameof(model.UnitId));
            if (!ModelState.IsValid) return View(model);
            try
            {
                if (!await _roleService.UpdateAsync(model, ct)) return NotFound();
                TempData["Success"] = "Rol başarıyla güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(model);
            }
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(int id, bool isActive, CancellationToken ct)
        {
            try
            {
                var ok = await _roleService.ChangeStatusAsync(id, isActive, ct);
                TempData[ok ? "Success" : "Error"] = ok ? "Rol durumu güncellendi." : "Rol bulunamadı.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Rol durumu değiştirilemedi: {RoleId}", id);
                TempData["Error"] = "İşlem gerçekleştirilemedi.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
