using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class WorkRequestMonitorController : Controller
{
    private readonly IWorkRequestMonitorService _monitor;
    private readonly IWebHostEnvironment _environment;
    public WorkRequestMonitorController(IWorkRequestMonitorService monitor, IWebHostEnvironment environment)
    { _monitor = monitor; _environment = environment; }
    private string FilesRoot => Path.Combine(_environment.ContentRootPath, "App_Data", "WorkRequestUploads");
    private static readonly Regex SafeStoredName = new("^[0-9a-fA-F]{32}\\.(pdf|png|jpg|jpeg)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private async Task<List<WorkRequestMonitorAttachment>> ReadAttachmentsAsync(int id, CancellationToken ct)
    {
        var jsonPath = Path.Combine(FilesRoot, id.ToString(), "attachments.json");
        if (!System.IO.File.Exists(jsonPath)) return new();
        var json = await System.IO.File.ReadAllTextAsync(jsonPath, ct);
        return JsonSerializer.Deserialize<List<WorkRequestMonitorAttachment>>(json) ?? new();
    }
    private int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0
        ? id : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] WorkRequestMonitorFilter filter, CancellationToken ct)
        => View(await _monitor.GetPageAsync(CurrentUserId, filter, ct));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await _monitor.GetDetailsAsync(CurrentUserId, id, ct);
        if (model is null) return NotFound();
        model.Attachments = await ReadAttachmentsAsync(id, ct);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Attachment(int id, string name, CancellationToken ct)
    {
        // Kapsam kontrolü: doğrudan URL ile başka birimin belgesi indirilemez.
        if (await _monitor.GetDetailsAsync(CurrentUserId, id, ct) is null) return NotFound();
        if (string.IsNullOrWhiteSpace(name) || !SafeStoredName.IsMatch(name)) return NotFound();
        var file = (await ReadAttachmentsAsync(id, ct)).FirstOrDefault(x => x.StoredName == name);
        if (file is null) return NotFound();
        var path = Path.Combine(FilesRoot, id.ToString(), file.StoredName);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, file.ContentType, Path.GetFileName(file.OriginalName));
    }

    // Eski URL'ler çalışmaya devam etsin; tek detay ekranına kalıcı yönlendirme.
    [HttpGet]
    public IActionResult Evaluate(int id) => RedirectToActionPermanent(nameof(Details), new { id });
}
