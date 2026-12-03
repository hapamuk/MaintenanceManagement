using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class WorkRequestPortalController : Controller
{
    private readonly IWorkRequestPortalService _service;
    private readonly IWebHostEnvironment _environment;
    public WorkRequestPortalController(IWorkRequestPortalService service, IWebHostEnvironment environment)
    {
        _service = service;
        _environment = environment;
    }
    private string PrivateFilesRoot => Path.Combine(_environment.ContentRootPath, "App_Data", "WorkRequestUploads");
    public sealed record StoredAttachment(string StoredName, string OriginalName, string ContentType, long Size);
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".jpg", ".jpeg", ".png" };
    private const long MaxAttachmentSize = 10 * 1024 * 1024;
    private static string GetContentType(string extension) => extension.ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", _ => "application/octet-stream"
    };
    private static async Task<bool> HasValidSignature(IFormFile file, CancellationToken ct)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        await using var stream = file.OpenReadStream();
        var signature = new byte[8];
        var count = await stream.ReadAsync(signature.AsMemory(), ct);
        if (ext == ".pdf") return count >= 5 && signature[0] == 0x25 && signature[1] == 0x50 && signature[2] == 0x44 && signature[3] == 0x46 && signature[4] == 0x2D;
        if (ext == ".jpg" || ext == ".jpeg") return count >= 3 && signature[0] == 0xFF && signature[1] == 0xD8 && signature[2] == 0xFF;
        if (ext == ".png") return count == 8 && signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10});
        return false;
    }
    private static void ValidateAttachments(IReadOnlyCollection<IFormFile> files)
    {
        if (files.Count > 5) throw new InvalidOperationException("En fazla 5 ek dosya yükleyebilirsiniz.");
        foreach (var file in files)
        {
            if (file.Length <= 0 || file.Length > MaxAttachmentSize || !AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
                throw new InvalidOperationException("Ek dosyalar PDF/JPG/PNG formatında, boş olmayan ve en fazla 10 MB olmalıdır.");
        }
    }
    private async Task<List<StoredAttachment>> ReadAttachmentsAsync(int id, CancellationToken ct)
    {
        var jsonPath = Path.Combine(PrivateFilesRoot, id.ToString(), "attachments.json");
        if (!System.IO.File.Exists(jsonPath)) return new List<StoredAttachment>();
        var json = await System.IO.File.ReadAllTextAsync(jsonPath, ct);
        return JsonSerializer.Deserialize<List<StoredAttachment>>(json) ?? new();
    }
    private async Task SaveAttachmentsAsync(int id, IReadOnlyCollection<IFormFile> files, CancellationToken ct)
    {
        if (files.Count == 0) return;
        var directory = Path.Combine(PrivateFilesRoot, id.ToString());
        Directory.CreateDirectory(directory);
        var records = new List<StoredAttachment>();
        try
        {
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
                var stored = Guid.NewGuid().ToString("N") + ext;
                var fullPath = Path.Combine(directory, stored);
                await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync:true))
                    await file.CopyToAsync(target, ct);
                records.Add(new StoredAttachment(stored, Path.GetFileName(file.FileName), GetContentType(ext), file.Length));
            }
            await System.IO.File.WriteAllTextAsync(Path.Combine(directory, "attachments.json"), JsonSerializer.Serialize(records), ct);
        }
        catch
        {
            foreach (var record in records)
            {
                var path = Path.Combine(directory, record.StoredName);
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
            throw;
        }
    }
    private int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id>0
        ? id : throw new UnauthorizedAccessException("Giriş yapan kullanıcı kimliği doğrulanamadı.");

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) => View(await _service.GetOptionsAsync(CurrentUserId,ct));

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromForm] CreatePortalRequest model, [FromForm] List<IFormFile>? Files, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"]="Lütfen zorunlu alanları kontrol edin.";
            return View(await _service.GetOptionsAsync(CurrentUserId,ct));
        }
        try
        {
            var attachments = (Files ?? new List<IFormFile>()).Where(f => f.Length > 0 || !string.IsNullOrWhiteSpace(f.FileName)).ToList();
            ValidateAttachments(attachments);
            foreach (var attachment in attachments)
                if (!await HasValidSignature(attachment,ct))
                    throw new InvalidOperationException("Dosya içeriği uzantısıyla uyuşmuyor: " + Path.GetFileName(attachment.FileName));
            var id=await _service.CreateAsync(CurrentUserId,model,ct);
            try
            {
                await SaveAttachmentsAsync(id,attachments,ct);
                TempData["Success"]="İş talebi kaydedildi.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TempData["Error"]="Talep kaydedildi ancak ek dosyalar saklanamadı. Lütfen sistem yöneticisine başvurun.";
            }
            return RedirectToAction(nameof(Details),new {id});
        }
        catch(InvalidOperationException ex)
        {
            TempData["Error"]=ex.Message;
            return View(await _service.GetOptionsAsync(CurrentUserId,ct));
        }
    }
    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken ct) => View(await _service.MyRequestsAsync(CurrentUserId,ct));
    [HttpGet]
    public async Task<IActionResult> Incoming(CancellationToken ct) => View(await _service.IncomingAsync(CurrentUserId,ct));
    // V18: Talep detayları tek merkezde görüntülenir.
    // Yeni detay ekranı erişim kontrolünü kendisi uygular.
    [HttpGet]
    public IActionResult Details(int id)
    {
        if (id <= 0) return NotFound();

        return RedirectToAction(
            "Details",
            "WorkRequestMonitor",
            new { area = "Admin", id });
    }
    [HttpGet]
    public async Task<IActionResult> Attachment(int id, string name, CancellationToken ct)
    {
        // Talebe erişim denetimi, indirme öncesi zorunludur.
        if (await _service.DetailsAsync(CurrentUserId,id,ct) == null) return NotFound();
        var attachments = await ReadAttachmentsAsync(id,ct);
        var record = attachments.FirstOrDefault(x => x.StoredName == name);
        if (record == null) return NotFound();
        var fullPath = Path.Combine(PrivateFilesRoot,id.ToString(),record.StoredName);
        if (!System.IO.File.Exists(fullPath)) return NotFound();
        return PhysicalFile(fullPath, record.ContentType, record.OriginalName);
    }
}
