using System.Security.Claims;
using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;
[Area("Admin")]
[Authorize]
public sealed class WorkRequestReviewController : Controller
{
    private readonly IWorkRequestReviewService _review;
    public WorkRequestReviewController(IWorkRequestReviewService review)=>_review=review;
    private int UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)&&id>0
        ? id : throw new UnauthorizedAccessException("Oturum kullanıcı kimliği bulunamadı.");

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(WorkRequestReviewCommand command,CancellationToken ct)
    {
        if(!ModelState.IsValid){TempData["ReviewError"]="Girdi geçerli değil.";return RedirectToAction("Details","WorkRequestMonitor",new{id=command.RequestId});}
        try{await _review.AddNoteAsync(UserId,command,ct);TempData["ReviewSuccess"]="Not kaydedildi.";}
        catch(InvalidOperationException ex){TempData["ReviewError"]=ex.Message;}
        return RedirectToAction("Details","WorkRequestMonitor",new{id=command.RequestId});
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(WorkRequestReviewCommand command,CancellationToken ct)
    {
        if(!ModelState.IsValid){TempData["ReviewError"]="İptal gerekçesi geçersiz.";return RedirectToAction("Details","WorkRequestMonitor",new{id=command.RequestId});}
        try{await _review.CancelAsync(UserId,command,ct);TempData["ReviewSuccess"]="Talep iptal edildi.";}
        catch(InvalidOperationException ex){TempData["ReviewError"]=ex.Message;}
        return RedirectToAction("Details","WorkRequestMonitor",new{id=command.RequestId});
    }

    [HttpGet]
    public async Task<IActionResult> History(int id,CancellationToken ct)
    {
        try{return Json(await _review.LogsAsync(UserId,id,ct));}
        catch(InvalidOperationException){return NotFound();}
    }
}
