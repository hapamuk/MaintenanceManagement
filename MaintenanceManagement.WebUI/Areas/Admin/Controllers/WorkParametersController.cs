using MaintenanceManagement.Application.DTOs.WorkParameters;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize] // Not: yalnız oturum kontrolü; yönetici yetkisi mevcut auth sisteminde ayrıca sınırlanmalıdır.
[Route("Admin/[controller]/[action]")]
public sealed class WorkParametersController : Controller
{
    private readonly IWorkParameterService _service;
    public WorkParametersController(IWorkParameterService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await _service.GetPageAsync(ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddType(AddWorkTypeDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("types", "İş türü bilgilerini kontrol edin.");
        try
        {
            var id = await _service.AddWorkTypeAsync(dto, ct);
            TempData["Success"] = "İş türü kaydedildi. Şimdi aynı iş türüne alt türler ekleyebilirsiniz.";
            return RedirectToAction(nameof(Index), new { tab = "subtypes", typeId = id });
        }
        catch (InvalidOperationException ex) { return Failure("types", ex.Message); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSubType(AddWorkSubTypeDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("subtypes", "İş alt türü bilgilerini kontrol edin.", dto.WorkTypeId);
        try
        {
            var id = await _service.AddWorkSubTypeAsync(dto, ct);
            TempData["Success"] = "Alt tür eklendi. Aynı iş türüne başka alt tür ekleyebilir veya ileri geçebilirsiniz.";
            return RedirectToAction(nameof(Index), new { tab = "subtypes", typeId = dto.WorkTypeId, subTypeId = id });
        }
        catch (InvalidOperationException ex) { return Failure("subtypes", ex.Message, dto.WorkTypeId); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRoutes(AddWorkSubTypeRoutesDto dto, string? next, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("routes", "En az bir organizasyon seçiniz.", 0, dto.WorkSubTypeId);
        try
        {
            await _service.AddRoutesAsync(dto, ct);
            TempData["Success"] = "Seçili organizasyonlar kaydedildi.";
            return RedirectToAction(nameof(Index), new { tab = next == "true" ? "reasons" : "routes", subTypeId = dto.WorkSubTypeId });
        }
        catch (InvalidOperationException ex) { return Failure("routes", ex.Message, 0, dto.WorkSubTypeId); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameDefinition(RenameWorkParameterDto dto, CancellationToken ct)
    {
        if (dto.Kind is not ("types" or "subtypes" or "reasons" or "results")) return BadRequest();
        if (!ModelState.IsValid) return Failure(dto.Kind, "Ad alanı geçersiz.", dto.TypeId, dto.SubTypeId, dto.ReasonId);
        try
        {
            await _service.RenameDefinitionAsync(dto, ct);
            TempData["Success"] = "Tanım güncellendi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { tab = dto.Kind, typeId = dto.TypeId, subTypeId = dto.SubTypeId, reasonId = dto.ReasonId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddRoute(AddWorkSubTypeRouteDto dto, CancellationToken ct) =>
        Execute(() => _service.AddRouteAsync(dto, ct), "routes", dto.WorkSubTypeId);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRolePermission(AddWorkSubTypeRoleDto dto, string? next, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("roles", "Rol ve izin alanlarını kontrol edin.", 0, dto.WorkSubTypeId);
        try
        {
            await _service.AddRolePermissionAsync(dto, ct);
            TempData["Success"] = "Rol ve izin eşleştirmesi kaydedildi.";
            return RedirectToAction(nameof(Index), new { tab = next == "true" ? "types" : "roles", subTypeId = dto.WorkSubTypeId });
        }
        catch (InvalidOperationException ex) { return Failure("roles", ex.Message, 0, dto.WorkSubTypeId); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReason(AddFailureReasonDto dto, string? next, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("reasons", "Arıza sebebi alanlarını kontrol edin.", 0, dto.WorkSubTypeId);
        try
        {
            await _service.AddReasonAsync(dto, ct);
            TempData["Success"] = "Arıza sebebi kaydedildi.";
            return RedirectToAction(nameof(Index), new { tab = next == "true" ? "results" : "reasons", subTypeId = dto.WorkSubTypeId });
        }
        catch (InvalidOperationException ex) { return Failure("reasons", ex.Message, 0, dto.WorkSubTypeId); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddResult(AddResolutionResultDto dto, string? next, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failure("results", "Arıza sonucu alanlarını kontrol edin.", 0, 0, dto.WorkFailureReasonId);
        try
        {
            await _service.AddResultAsync(dto, ct);
            TempData["Success"] = "Arıza sonucu kaydedildi.";
            return RedirectToAction(nameof(Index), new { tab = next == "true" ? "roles" : "results", reasonId = dto.WorkFailureReasonId });
        }
        catch (InvalidOperationException ex) { return Failure("results", ex.Message, 0, 0, dto.WorkFailureReasonId); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeDefinitionStatus(string kind, int id, bool isActive, int typeId, int subTypeId, int reasonId, CancellationToken ct)
    {
        if (kind is not ("types" or "subtypes" or "routes" or "reasons" or "results"))
            return BadRequest();
        try
        {
            await _service.ChangeDefinitionStatusAsync(kind, id, isActive, ct);
            TempData["Success"] = isActive ? "Kayıt aktifleştirildi." : "Kayıt pasifleştirildi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { tab = kind, typeId, subTypeId, reasonId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRolePermissionStatus(int id, bool isActive, int subTypeId, CancellationToken ct)
    {
        try
        {
            await _service.ChangeRolePermissionStatusAsync(id, isActive, ct);
            TempData["Success"] = isActive ? "Eşleştirme etkinleştirildi." : "Eşleştirme pasifleştirildi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { tab = "roles", subTypeId });
    }

    private async Task<IActionResult> Execute(Func<Task> action, string tab, int subTypeId = 0, int reasonId = 0)
    {
        if (!ModelState.IsValid) return Failure(tab, "Alanları doğru doldurun.", 0, subTypeId, reasonId);
        try
        {
            await action();
            TempData["Success"] = "Parametre kaydedildi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index), new { tab, subTypeId, reasonId });
    }

    private IActionResult Failure(string tab, string message, int typeId = 0, int subTypeId = 0, int reasonId = 0)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index), new { tab, typeId, subTypeId, reasonId });
    }
}
