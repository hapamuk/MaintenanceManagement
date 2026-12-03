using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrders;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class WorkOrderWorkflowController : Controller
{
    private readonly IWorkOrderWorkflowService _workflow;
    private readonly ApplicationDbContext _db;
    public WorkOrderWorkflowController(IWorkOrderWorkflowService workflow, ApplicationDbContext db)
    {
        _workflow = workflow;
        _db = db;
    }
    private int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0
        ? id : throw new UnauthorizedAccessException("Oturum kullanıcı numarası bulunamadı.");

    [HttpGet]
    public async Task<IActionResult> Convert(int id, CancellationToken ct)
    {
        var actorUnitId = await _db.Users.AsNoTracking()
            .Where(x => x.Id == CurrentUserId && x.IsActive)
            .Select(x => x.PrimaryUnitId).SingleOrDefaultAsync(ct);
        var request = await _db.WorkRequests.AsNoTracking()
            .Where(x => x.Id == id && x.ResponsibleUnitId == actorUnitId &&
                        x.SubmittedAt.HasValue && x.Status == WorkRequestStatusEnum.Draft)
            .Select(x => new { x.Id, x.RequestNumber, UnitName = x.ResponsibleUnit.Name,
                               x.ResponsibleUnitId, SubType = x.WorkSubType.Name })
            .SingleOrDefaultAsync(ct);
        if (request == null) return NotFound();

        var teams = await _db.Teams.AsNoTracking()
            .Where(x => x.IsActive && x.UnitId == request.ResponsibleUnitId)
            .OrderBy(x => x.Name)
            .Select(x => new WorkflowTeamOption { Id = x.Id, Name = x.Name })
            .ToListAsync(ct);
        var ids = teams.Select(x => x.Id).ToArray();
        var members = await _db.TeamMembers.AsNoTracking()
            .Where(x => ids.Contains(x.TeamId) && x.IsActive && !x.LeftAt.HasValue && x.User.IsActive)
            .OrderBy(x => x.User.FirstName).ThenBy(x => x.User.LastName)
            .Select(x => new WorkflowMemberOption
            {
                TeamId = x.TeamId, UserId = x.UserId,
                FullName = x.User.FirstName + " " + x.User.LastName
            }).ToListAsync(ct);
        return View(new ConvertRequestPageVm
        {
            WorkRequestId = request.Id, RequestNumber = request.RequestNumber,
            ResponsibleUnit = request.UnitName, WorkSubType = request.SubType,
            Teams = teams, Members = members
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Convert(ConvertRequestToWorkOrderDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["ReviewError"] = "Takım ve en az bir personel seçiniz.";
            return RedirectToAction("Convert", new { id = dto.WorkRequestId });
        }
        try
        {
            var workOrderId = await _workflow.ConvertAsync(dto, CurrentUserId, ct);
            var number = await _db.WorkOrders.AsNoTracking()
                .Where(x => x.Id == workOrderId)
                .Select(x => x.WorkOrderNumber)
                .SingleAsync(ct);
            TempData["ReviewSuccess"] = $"İş emri oluşturuldu: {number}.";
            return RedirectToAction("Details", "WorkRequestMonitor", new { area = "Admin", id = dto.WorkRequestId });
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.DataAnnotations.ValidationException || ex is UnauthorizedAccessException)
        {
            TempData["ReviewError"] = ex.Message;
            return RedirectToAction("Convert", new { id = dto.WorkRequestId });
        }
    }
}
