using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using MaintenanceManagement.Application.DTOs.WorkOrderManagement;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;
[Area("Admin")][Authorize]
public sealed class WorkOrderV20Controller : Controller {
 private readonly IWorkOrderV20Service _service;
 private readonly IWorkOrderWorkflowService _workflow;
 private readonly IWorkOrderExecutionService _execution;
 private readonly IWebHostEnvironment _environment;
 private string FilesRoot=>Path.Combine(_environment.ContentRootPath,"App_Data","WorkOrderUploads");
 public sealed record UploadedOrderAttachment(string StoredName,string OriginalName,string ContentType,long Size);
 public WorkOrderV20Controller(IWorkOrderV20Service service,IWorkOrderWorkflowService workflow,IWorkOrderExecutionService execution,IWebHostEnvironment environment){_service=service;_workflow=workflow;_execution=execution;_environment=environment;}
 private int Actor=>int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)&&id>0?id:throw new UnauthorizedAccessException("Oturum kimliği bulunamadı.");
 [HttpGet] public async Task<IActionResult> Index([FromQuery]WorkOrderMonitorV20Filter filter,CancellationToken ct){
  try{ViewBag.Filter=filter;return View(await _service.FilterAsync(Actor,filter,ct));}catch(UnauthorizedAccessException){return Forbid();}}
 [HttpGet] public async Task<IActionResult> Create(CancellationToken ct){try{return View(await _service.GetCreateOptionsAsync(Actor,ct));}catch(UnauthorizedAccessException){return Forbid();}}
 [HttpGet] public async Task<IActionResult> TeamMembers(int teamId,CancellationToken ct){
  try{return Json(await _service.CreateTeamMembersAsync(Actor,teamId,ct));}catch(UnauthorizedAccessException){return Forbid();}catch(ValidationException ex){return BadRequest(ex.Message);}}
 [HttpGet] public async Task<IActionResult> Details(int id,CancellationToken ct){
  try { var model=await _service.DetailsAsync(Actor,id,ct);if(model==null)return NotFound();
    ViewBag.OrderAttachments=await LoadOrderAttachmentsAsync(id,ct);
    if (model.PlannedMaintenanceId.HasValue && model.CanManage && !model.HasAssignment &&
        model.Status == MaintenanceManagement.Domain.Enums.WorkStatusEnum.New)
      ViewBag.AssignmentTeams = await _service.GetAssignmentTeamsAsync(Actor,id,ct);
    ViewBag.Execution=await _execution.GetAsync(id,Actor,ct);
    return View(model); }
  catch(UnauthorizedAccessException){return Forbid();}
 }
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> AssignPlanned(int id,int teamId,List<int> assignedUserIds,CancellationToken ct){
  try{await _service.AssignPoolOrderAsync(Actor,id,teamId,assignedUserIds,ct);
    TempData["Success"]="Planlı bakım iş emri takıma ve personele atandı.";}
  catch(UnauthorizedAccessException){return Forbid();}
  catch(Exception ex) when(ex is ValidationException or InvalidOperationException){TempData["Error"]=ex.Message;}
  return RedirectToAction(nameof(Details),new{id});
 }
 [HttpPost][ValidateAntiForgeryToken] public async Task<IActionResult> Start(int id,CancellationToken ct){
  try { await _workflow.StartAsync(id,Actor,ct);TempData["Success"]="İş emri başlatıldı."; }
  catch(UnauthorizedAccessException){return Forbid();}
  catch(Exception ex) when(ex is ValidationException or InvalidOperationException){TempData["Error"]=ex.Message;}
  return RedirectToAction(nameof(Details),new{id});
 }
 [HttpPost][ValidateAntiForgeryToken] public async Task<IActionResult> Create(
     [FromForm]WorkOrderCreateV20Command dto,[FromForm]List<IFormFile>? Files,CancellationToken ct){
  if (!ApplyMapCoordinates((lat,lng)=>{dto.Latitude=lat;dto.Longitude=lng;})) {
   const string message="Konum koordinatları geçersiz. Haritadan noktayı yeniden seçiniz.";
   if(IsWizardAjax)return BadRequest(new {message,step=3});
   TempData["Error"]=message;return RedirectToAction(nameof(Create));
  }
  if (!ModelState.IsValid) {
   const string message="Lütfen zorunlu alanları kontrol edin.";
   if(IsWizardAjax)return BadRequest(new {message,step=FindWizardErrorStep()});
   TempData["Error"]=message;return RedirectToAction(nameof(Create));
  }
  try {
   var uploads=(Files??new()).Where(x=>x.Length>0||!string.IsNullOrWhiteSpace(x.FileName)).ToList();
   await ValidateFilesAsync(uploads,ct);
   var id=await _service.CreateAsync(Actor,dto,ct);
   try {await SaveOrderAttachmentsAsync(id,uploads,ct);TempData["Success"]="İş emri oluşturuldu.";}
   catch(IOException){TempData["Error"]="İş emri oluşturuldu ancak ek belgeler kaydedilemedi.";}
   var url=Url.Action(nameof(Details),new{id});
   if(IsWizardAjax)return Json(new {success=true,redirectUrl=url});
   return RedirectToAction(nameof(Details),new{id});
  }
  catch(UnauthorizedAccessException){return Forbid();}
  catch(Exception ex)when(ex is ValidationException or InvalidOperationException or ArgumentException){
   if(IsWizardAjax)return BadRequest(new {message=ex.Message,step=FindWizardErrorStep(ex.Message)});
   TempData["Error"]=ex.Message;return RedirectToAction(nameof(Create));
  }
 }
 private int FindWizardErrorStep(string? message=null) {
  if(!string.IsNullOrEmpty(message)) {
    if(message.Contains("koordinat",StringComparison.OrdinalIgnoreCase)||message.Contains("konum",StringComparison.OrdinalIgnoreCase))return 3;
    if(message.Contains("dosya",StringComparison.OrdinalIgnoreCase)||message.Contains("belge",StringComparison.OrdinalIgnoreCase))return 4;
    if(message.Contains("takım",StringComparison.OrdinalIgnoreCase)||message.Contains("personel",StringComparison.OrdinalIgnoreCase)||message.Contains("üye",StringComparison.OrdinalIgnoreCase))return 5;
    if(message.Contains("tür",StringComparison.OrdinalIgnoreCase))return 1;
    if(message.Contains("demirbaş",StringComparison.OrdinalIgnoreCase))return 2;
  }
  foreach(var key in ModelState.Keys.Where(k=>ModelState[k]?.Errors.Count>0)) {
    if(key.Contains("Latitude",StringComparison.OrdinalIgnoreCase)||key.Contains("Longitude",StringComparison.OrdinalIgnoreCase)||key.Contains("Location",StringComparison.OrdinalIgnoreCase))return 3;
    if(key.Contains("Team",StringComparison.OrdinalIgnoreCase)||key.Contains("Assigned",StringComparison.OrdinalIgnoreCase))return 5;
    if(key.Contains("Description",StringComparison.OrdinalIgnoreCase)||key.Contains("Files",StringComparison.OrdinalIgnoreCase))return 4;
    if(key.Contains("Asset",StringComparison.OrdinalIgnoreCase))return 2;
    if(key.Contains("Type",StringComparison.OrdinalIgnoreCase))return 1;
  }
  return 6;
 }
 private static bool TryReadMapCoordinate(IFormCollection form, string key, out decimal? value)
    {
        value = null;
        var raw = form[key].ToString().Trim();
        if (raw.Length == 0) return true;
        if (!decimal.TryParse(raw, System.Globalization.NumberStyles.AllowLeadingSign |
            System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out var coordinate)) return false;
        value = coordinate;
        return true;
    }
    private bool ApplyMapCoordinates(Action<decimal?, decimal?> assign)
    {
        if (!TryReadMapCoordinate(Request.Form, "Latitude", out var latitude) ||
            !TryReadMapCoordinate(Request.Form, "Longitude", out var longitude)) return false;
        ModelState.Remove("Latitude");
        ModelState.Remove("Longitude");
        assign(latitude, longitude);
        return latitude.HasValue == longitude.HasValue &&
               (!latitude.HasValue || (latitude.Value >= -90 && latitude.Value <= 90 &&
                                        longitude!.Value >= -180 && longitude.Value <= 180));
    }
    private bool IsWizardAjax => Request.Headers["X-Requested-With"] == "XMLHttpRequest";
 private static readonly HashSet<string> AllowedExt=new(StringComparer.OrdinalIgnoreCase){".pdf",".jpg",".jpeg",".png"};
 private static string Mime(string extension)=>extension.ToLowerInvariant() switch {
  ".pdf"=>"application/pdf", ".jpg" or ".jpeg"=>"image/jpeg", ".png"=>"image/png",_=>"application/octet-stream"};
 private static async Task ValidateFilesAsync(List<IFormFile> uploads,CancellationToken ct){
  if(uploads.Count>5)throw new ValidationException("En fazla 5 dosya eklenebilir.");
  foreach(var file in uploads){
   var ext=Path.GetExtension(file.FileName);
   if(file.Length<=0||file.Length>10*1024*1024||!AllowedExt.Contains(ext))
     throw new ValidationException("Dosya PDF/JPG/PNG biçiminde ve en fazla 10 MB olmalıdır.");
   await using var st=file.OpenReadStream();var signature=new byte[8];
   var read=await st.ReadAsync(signature.AsMemory(),ct);
   bool ok=ext.ToLowerInvariant() switch {
    ".pdf"=>read>=5&&signature[0]==37&&signature[1]==80&&signature[2]==68&&signature[3]==70&&signature[4]==45,
    ".jpg" or ".jpeg"=>read>=3&&signature[0]==255&&signature[1]==216&&signature[2]==255,
    ".png"=>read==8&&signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}),_=>false};
   if(!ok)throw new ValidationException("Dosya içeriği uzantısıyla uyumlu değil: "+Path.GetFileName(file.FileName));
  }
 }
 private async Task SaveOrderAttachmentsAsync(int id,List<IFormFile> files,CancellationToken ct){
  if(files.Count==0)return;
  var dir=Path.Combine(FilesRoot,id.ToString());Directory.CreateDirectory(dir);
  var manifest=new List<UploadedOrderAttachment>();
  try{
   foreach(var file in files){
    var ext=Path.GetExtension(file.FileName).ToLowerInvariant();
    var stored=Guid.NewGuid().ToString("N")+ext;
    await using(var dst=new FileStream(Path.Combine(dir,stored),FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
       await file.CopyToAsync(dst,ct);
    manifest.Add(new(stored,Path.GetFileName(file.FileName),Mime(ext),file.Length));
   }
   await System.IO.File.WriteAllTextAsync(Path.Combine(dir,"attachments.json"),JsonSerializer.Serialize(manifest),ct);
  }catch{foreach(var f in manifest){var path=Path.Combine(dir,f.StoredName);if(System.IO.File.Exists(path))System.IO.File.Delete(path);}throw;}
 }
 private async Task<List<UploadedOrderAttachment>> LoadOrderAttachmentsAsync(int id,CancellationToken ct){
  var file=Path.Combine(FilesRoot,id.ToString(),"attachments.json");
  return System.IO.File.Exists(file)?JsonSerializer.Deserialize<List<UploadedOrderAttachment>>(await System.IO.File.ReadAllTextAsync(file,ct))??new():new();
 }
 [HttpGet] public async Task<IActionResult> Attachment(int id,string name,CancellationToken ct){
  try{if(await _service.DetailsAsync(Actor,id,ct)==null)return NotFound();}
  catch(UnauthorizedAccessException){return Forbid();}
  var attachments=await LoadOrderAttachmentsAsync(id,ct);
  var match=attachments.FirstOrDefault(x=>x.StoredName==name);if(match==null)return NotFound();
  var file=Path.Combine(FilesRoot,id.ToString(),match.StoredName);
  return System.IO.File.Exists(file)?PhysicalFile(file,match.ContentType,match.OriginalName):NotFound();
 }
}
