using MaintenanceManagement.Application.DTOs.WorkParameters;
using MaintenanceManagement.Application.DTOS.WorkFailureCatalogDtos;
using MaintenanceManagement.Application.DTOS.WorkTypeCatalogDtos;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

// V5: Bağımsız yönetim ekranları. Mevcut WorkParametersController ve V4 servisi korunur.
[Area("Admin")]
[Authorize] // Üretimde kurumsal yönetici politikanızla sınırlandırın.
[Route("Admin/[controller]/[action]")]
public sealed class WorkParameterManagementController : Controller
{
    private readonly IWorkParameterService _service;
    private readonly IWorkSubTypeRoleAssignmentService _roleLinks;
    private readonly IWorkAccessV7Service _accessV7;
    private readonly IWorkFailureCatalogService _failureCatalog;
    private readonly IWorkTypeSubTypeCatalogService _typeCatalog;
    public WorkParameterManagementController(
        IWorkParameterService service, IWorkSubTypeRoleAssignmentService roleLinks,
        IWorkAccessV7Service accessV7, IWorkFailureCatalogService failureCatalog,
        IWorkTypeSubTypeCatalogService typeCatalog)
    {
        _service = service;
        _roleLinks = roleLinks;
        _accessV7 = accessV7;
        _failureCatalog = failureCatalog;
        _typeCatalog = typeCatalog;
    }

    [HttpGet] public async Task<IActionResult> Types(CancellationToken ct) => View(await _service.GetPageAsync(ct));
    [HttpGet]
    public async Task<IActionResult> SubTypes(int typeId = 0, CancellationToken ct = default)
    {
        ViewBag.SubTypePool = await _typeCatalog.GetAsync(typeId, ct);
        return View(await _service.GetPageAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveSubTypes(int typeId, List<int> subTypeIds,
        bool assign, CancellationToken ct)
    {
        try
        {
            int count = await _typeCatalog.ChangeAsync(typeId, subTypeIds, assign, ct);
            TempData["Success"] = $"{count} iş alt türü eşleştirmesi güncellendi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(SubTypes), new { typeId });
    }
    [HttpGet] public async Task<IActionResult> Organizations(int unitId = 0, CancellationToken ct = default)
        => View(await _accessV7.GetOrganizationsAsync(unitId, ct));
    [HttpGet]
    public async Task<IActionResult> Roles(int roleId = 0, CancellationToken ct = default)
        => View(await _accessV7.GetRoleScopesAsync(roleId, ct));

    // V8 - Rol merkezli iş alt türü havuzları.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveRoleSubTypes(int roleId,
        List<int> subTypeIds, int scope, bool assign, CancellationToken ct)
    {
        try
        {
            var count = await _accessV7.ChangeRoleSubTypesAsync(
                roleId, subTypeIds, scope, assign, ct);
            TempData["Success"] = $"{count} iş alt türü {(assign ? "atandı" : "pasifleştirildi")}.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Roles), new { roleId });
    }

    // V7: Ok tuşlarıyla havuzlar arası değişim. İşlem anında DB'ye kaydedilir.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveOrganizations(int unitId, List<int> subTypeIds, bool assign,
        CancellationToken ct)
    {
        try
        {
            int count = await _accessV7.ChangeOrganizationsAsync(unitId, subTypeIds, assign, ct);
            TempData["Success"] = $"{count} iş alt türü bağlantısı {(assign ? "eklendi" : "pasifleştirildi")}.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Organizations), new { unitId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveRoleScope(int subTypeId, List<int> roleIds, int scope,
        bool assign, CancellationToken ct)
    {
        try
        {
            int count = await _accessV7.ChangeRolesAsync(subTypeId, roleIds, scope, assign, ct);
            TempData["Success"] = $"{count} rol {(scope == 1 ? "talep" : "iş emri")} kapsamı güncellendi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Roles), new { subTypeId });
    }

    // V9: Mevcut tanımların yeniden kullanılabildiği havuzlar.
    [HttpGet]
    public async Task<IActionResult> Reasons(int subTypeId = 0, CancellationToken ct = default)
    {
        ViewBag.NavParameters = await _service.GetPageAsync(ct);
        return View(await _failureCatalog.GetReasonsAsync(subTypeId, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Results(int reasonId = 0, CancellationToken ct = default)
    {
        ViewBag.NavParameters = await _service.GetPageAsync(ct);
        return View(await _failureCatalog.GetResultsAsync(reasonId, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveFailureReasons(int subTypeId, List<int> reasonIds,
        bool assign, CancellationToken ct)
    {
        try
        {
            var count = await _failureCatalog.ChangeReasonsAsync(subTypeId, reasonIds, assign, ct);
            TempData["Success"] = $"{count} arıza sebebi bağlantısı güncellendi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Reasons), new { subTypeId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveFailureResults(int reasonId, List<int> resultIds,
        bool assign, CancellationToken ct)
    {
        try
        {
            var count = await _failureCatalog.ChangeResultsAsync(reasonId, resultIds, assign, ct);
            TempData["Success"] = $"{count} arıza sonucu bağlantısı güncellendi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Results), new { reasonId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateType(AddWorkTypeDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failed(nameof(Types), "İş türü adını kontrol edin.");
        return await Run(nameof(Types), async () => await _service.AddWorkTypeAsync(dto, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubType(AddWorkSubTypeDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failed(nameof(SubTypes), "İş alt türü alanlarını kontrol edin.", dto.WorkTypeId);
        return await Run(nameof(SubTypes), async () => await _service.AddWorkSubTypeAsync(dto, ct), dto.WorkTypeId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateReason(AddFailureReasonDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failed(nameof(Reasons), "Arıza sebebi alanlarını kontrol edin.", 0, dto.WorkSubTypeId);
        return await Run(nameof(Reasons), () => _service.AddReasonAsync(dto, ct), 0, dto.WorkSubTypeId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateResult(AddResolutionResultDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return Failed(nameof(Results), "Arıza sonucu alanlarını kontrol edin.", 0, 0, dto.WorkFailureReasonId);
        return await Run(nameof(Results), () => _service.AddResultAsync(dto, ct), 0, 0, dto.WorkFailureReasonId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddOrganizations(AddWorkSubTypeRoutesDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid || dto.UnitIds.Count == 0)
            return Failed(nameof(Organizations), "En az bir organizasyon seçiniz.", 0, dto.WorkSubTypeId);
        return await Run(nameof(Organizations), () => _service.AddRoutesAsync(dto, ct), 0, dto.WorkSubTypeId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRoles(SaveWorkRoleAssignmentsDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid || dto.RoleIds.Count == 0)
            return Failed(nameof(Roles), "İş alt türünü ve en az bir rolü seçiniz.", 0, dto.WorkSubTypeId);
        try
        {
            var count = await _roleLinks.SaveAsync(dto, ct);
            TempData["Success"] = count > 0
                ? $"{count} rol bağlantısı kaydedildi. Aşağıdaki Kaydedilen Roller bölümünde görebilirsiniz."
                : "Bu roller zaten aktif bağlantı olarak kayıtlı.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Roles), new { subTypeId = dto.WorkSubTypeId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeSavedRoleStatus(int id, bool isActive,
        int subTypeId, CancellationToken ct)
    {
        try
        {
            await _roleLinks.ChangeStatusAsync(id, isActive, ct);
            TempData["Success"] = isActive ? "Rol bağlantısı aktifleştirildi." : "Rol bağlantısı pasifleştirildi.";
        }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Roles), new { subTypeId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(RenameWorkParameterDto dto, string returnPage, CancellationToken ct)
    {
        var page = AllowedPage(returnPage);
        if (!ModelState.IsValid) return Failed(page, "Yeni adı kontrol edin.", dto.TypeId, dto.SubTypeId, dto.ReasonId);
        return await Run(page, () => _service.RenameDefinitionAsync(dto, ct), dto.TypeId, dto.SubTypeId, dto.ReasonId);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Status(string kind, int id, bool isActive, string returnPage,
        int typeId, int subTypeId, int reasonId, int unitId, CancellationToken ct)
    {
        var page = AllowedPage(returnPage);
        if (kind is not ("types" or "subtypes" or "routes" or "reasons" or "results")) return BadRequest();
        return await Run(page, () => _service.ChangeDefinitionStatusAsync(kind, id, isActive, ct), typeId, subTypeId, reasonId, unitId);
    }

    private static string AllowedPage(string? page) => page switch
    {
        nameof(Types) => nameof(Types), nameof(SubTypes) => nameof(SubTypes),
        nameof(Organizations) => nameof(Organizations), nameof(Roles) => nameof(Roles),
        nameof(Reasons) => nameof(Reasons), nameof(Results) => nameof(Results),
        _ => nameof(Types)
    };

    private IActionResult Failed(string page, string error, int typeId = 0, int subTypeId = 0, int reasonId = 0, int unitId = 0)
    {
        TempData["Error"] = error;
        return RedirectToAction(page, new { typeId, subTypeId, reasonId, unitId });
    }

    private async Task<IActionResult> Run(string page, Func<Task> command,
        int typeId = 0, int subTypeId = 0, int reasonId = 0, int unitId = 0)
    {
        try { await command(); TempData["Success"] = "İşlem başarıyla kaydedildi."; }
        catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(page, new { typeId, subTypeId, reasonId, unitId });
    }
}
