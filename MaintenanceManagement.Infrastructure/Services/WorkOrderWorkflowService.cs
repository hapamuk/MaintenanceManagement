using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrders;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class WorkOrderWorkflowService : IWorkOrderWorkflowService
{
    private readonly ApplicationDbContext _db;
    private readonly IWorkOrderNumberService _numberService;
    public WorkOrderWorkflowService(ApplicationDbContext db, IWorkOrderNumberService numberService)
    { _db = db; _numberService = numberService; }

    public async Task<int> ConvertAsync(ConvertRequestToWorkOrderDto dto, int actorUserId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (actorUserId <= 0 || dto.WorkRequestId <= 0 || dto.TeamId <= 0)
            throw new ValidationException("Talep, takım veya işlem yapan kullanıcı geçersiz.");

        var selectedUsers = dto.AssignedUserIds?.Distinct().ToArray() ?? Array.Empty<int>();
        if (selectedUsers.Length == 0 || selectedUsers.Any(x => x <= 0))
            throw new ValidationException("En az bir geçerli takım personeli seçilmelidir.");
        if (dto.PlannedStartUtc.HasValue && dto.PlannedEndUtc.HasValue &&
            dto.PlannedEndUtc < dto.PlannedStartUtc)
            throw new ValidationException("Bitiş tarihi başlangıçtan önce olamaz.");
        if (dto.EvaluationNote?.Length > 1000)
            throw new ValidationException("Değerlendirme notu en fazla 1000 karakter olabilir.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await _db.WorkRequests.SingleOrDefaultAsync(x => x.Id == dto.WorkRequestId, ct)
            ?? throw new ValidationException("İş talebi bulunamadı.");
        if (!request.SubmittedAt.HasValue || request.Status != WorkRequestStatusEnum.Draft)
            throw new InvalidOperationException("Yalnızca gönderilmiş yeni talepler iş emrine dönüştürülebilir.");
        if (await _db.WorkOrders.AnyAsync(x => x.WorkRequestId == request.Id, ct))
            throw new InvalidOperationException("Bu talep daha önce iş emrine dönüştürülmüş.");

        // Şimdilik rol yetkisi yok; başka birimin talebini işleme güvenlik engeli vardır.
        var actor = await _db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == actorUserId && x.IsActive, ct)
            ?? throw new UnauthorizedAccessException("Aktif kullanıcı bulunamadı.");
        if (actor.PrimaryUnitId != request.ResponsibleUnitId)
            throw new UnauthorizedAccessException("Başka bir organizasyonun talebini dönüştüremezsiniz.");

        var team = await _db.Teams.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == dto.TeamId && x.IsActive && x.UnitId == request.ResponsibleUnitId, ct)
            ?? throw new ValidationException("Takım talebi karşılayan organizasyona bağlı değil veya pasif.");
        var members = await _db.TeamMembers.AsNoTracking()
            .Where(x => x.TeamId == team.Id && x.IsActive && !x.LeftAt.HasValue &&
                        selectedUsers.Contains(x.UserId) && x.User.IsActive)
            .Select(x => new { x.Id, x.UserId }).ToListAsync(ct);
        if (members.Count != selectedUsers.Length)
            throw new ValidationException("Seçilen personellerin tamamı aktif takım üyesi olmalıdır.");

        var now = DateTime.UtcNow;
        var title = string.IsNullOrWhiteSpace(request.Title)
            ? $"İş Talebi {request.RequestNumber}" : request.Title.Trim();
        if (title.Length > 200) title = title[..200];
        var workOrder = new WorkOrder
        {
            WorkOrderNumber = await _numberService.NextAsync(ct),
            Title = title,
            Description = request.Description,
            AssetId = request.AssetId,
            WorkRequestId = request.Id,
            ResponsibleUnitId = request.ResponsibleUnitId,
            TeamId = team.Id,
            WorkSubTypeId = request.WorkSubTypeId,
            CreatedByUserId = actorUserId,
            Status = WorkStatusEnum.New,
            Priority = request.Priority,
            PlannedStartDate = dto.PlannedStartUtc,
            PlannedEndDate = dto.PlannedEndUtc
        };
        _db.WorkOrders.Add(workOrder);
        request.Status = WorkRequestStatusEnum.ConvertedToWorkOrder;

        // Önce Id al; numarayı aynı transaction içinde kesinleştir.
        await _db.SaveChangesAsync(ct);
        workOrder.WorkOrderNumber = await _numberService.FinalizeAsync(workOrder.Id, ct);

        _db.WorkRequestActions.Add(new WorkRequestAction
        {
            WorkRequestId = request.Id,
            PerformedByUserId = actorUserId,
            ActionType = WorkRequestActionTypeEnum.Converted,
            Description = $"Talep iş emrine dönüştürüldü. Oluşan İş Emri: {workOrder.WorkOrderNumber}. Takım: {team.Name}." +
                          (string.IsNullOrWhiteSpace(dto.EvaluationNote) ? "" : " Not: " + dto.EvaluationNote.Trim()),
            PerformedAt = now
        });
        await _db.SaveChangesAsync(ct);

        _db.WorkOrderStatusHistories.Add(new WorkOrderStatusHistory
        {
            WorkOrderId = workOrder.Id,
            PreviousStatus = null,
            NewStatus = WorkStatusEnum.New,
            ChangedByUserId = actorUserId,
            ChangedAt = now,
            Description = "İş talebinden oluşturuldu."
        });
        _db.WorkOrderActions.Add(new WorkOrderAction
        {
            WorkOrderId = workOrder.Id,
            PerformedByUserId = actorUserId,
            PerformedAt = now,
            Description = $"{request.RequestNumber} numaralı talepten iş emri oluşturuldu."
        });
        foreach (var member in members)
            _db.WorkOrderPersonnels.Add(new WorkOrderPersonnel
            {
                WorkOrderId = workOrder.Id,
                TeamMemberId = member.Id,
                AssignedByUserId = actorUserId,
                AssignedAt = now,
                IsActive = true
            });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return workOrder.Id;
    }

    public async Task StartAsync(int workOrderId, int actorUserId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var workOrder = await _db.WorkOrders.SingleOrDefaultAsync(x => x.Id == workOrderId, ct)
            ?? throw new ValidationException("İş emri bulunamadı.");
        if (workOrder.Status != WorkStatusEnum.New)
            throw new InvalidOperationException("Yalnızca yeni iş emri başlatılabilir.");
        if (!await HasActiveAssignmentAsync(workOrderId, actorUserId, ct))
            throw new UnauthorizedAccessException("İşi yalnızca atanmış aktif personel başlatabilir.");
        var now = DateTime.UtcNow;
        workOrder.Status = WorkStatusEnum.InProgress;
        workOrder.StartedAt = now;
        _db.WorkOrderStatusHistories.Add(new WorkOrderStatusHistory
        {
            WorkOrderId = workOrderId, PreviousStatus = WorkStatusEnum.New,
            NewStatus = WorkStatusEnum.InProgress, ChangedByUserId = actorUserId,
            ChangedAt = now, Description = "İş emri başlatıldı."
        });
        _db.WorkOrderActions.Add(new WorkOrderAction
        {
            WorkOrderId = workOrderId, PerformedByUserId = actorUserId,
            PerformedAt = now, Description = "İş emri başlatıldı."
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RecordHoursAsync(WorkOrderWorkEntryDto dto, int actorUserId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (dto.WorkOrderId <= 0 || dto.Hours <= 0 || dto.Hours > 24)
            throw new ValidationException("Bir işlem için çalışma süresi 0 ile 24 saat arasında olmalıdır.");
        if (dto.TeamMemberUserId != actorUserId)
            throw new UnauthorizedAccessException("Çalışma süresini yalnızca işlemi yapan personel kaydedebilir.");
        if (!await HasActiveAssignmentAsync(dto.WorkOrderId, actorUserId, ct))
            throw new UnauthorizedAccessException("İş emrine atanmış aktif personel bulunamadı.");
        var order = await _db.WorkOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == dto.WorkOrderId, ct);
        if (order?.Status != WorkStatusEnum.InProgress)
            throw new InvalidOperationException("Çalışma süresi yalnızca devam eden işte girilebilir.");
        var minutes = checked((int)Math.Round(dto.Hours * 60, 0, MidpointRounding.AwayFromZero));
        if (minutes <= 0) throw new ValidationException("En az bir dakika giriniz.");
        _db.WorkOrderActions.Add(new WorkOrderAction
        {
            WorkOrderId = dto.WorkOrderId, PerformedByUserId = actorUserId,
            PerformedAt = DateTime.UtcNow, Description = "Çalışma süresi kaydedildi.",
            LaborMinutes = minutes, Notes = dto.Description?.Trim()
        });
        await _db.SaveChangesAsync(ct);
    }

    private Task<bool> HasActiveAssignmentAsync(int orderId, int userId, CancellationToken ct) =>
        _db.WorkOrderPersonnels.AsNoTracking().AnyAsync(x =>
            x.WorkOrderId == orderId && x.IsActive && !x.ReleasedAt.HasValue &&
            x.TeamMember.UserId == userId && x.TeamMember.IsActive &&
            !x.TeamMember.LeftAt.HasValue && x.TeamMember.User.IsActive &&
            x.TeamMember.TeamId == x.WorkOrder.TeamId, ct);
}
