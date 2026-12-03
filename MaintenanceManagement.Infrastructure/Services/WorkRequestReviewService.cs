using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// Yetki geliştirilince rol kontrolü eklenmelidir. Şimdilik aktif kullanıcı +
/// ResponsibleUnitId == PrimaryUnitId sınırı geçerlidir.
/// </summary>
public sealed class WorkRequestReviewService : IWorkRequestReviewService
{
    private readonly ApplicationDbContext _db;
    public WorkRequestReviewService(ApplicationDbContext db) => _db=db;

    private async Task<int> ActorUnitAsync(int userId, CancellationToken ct)
    {
        var unit = await _db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => (int?)x.PrimaryUnitId).SingleOrDefaultAsync(ct);
        return unit is > 0 ? unit.Value : throw new InvalidOperationException("Aktif kullanıcı bulunamadı.");
    }

    private async Task<WorkRequest> OpenRequestAsync(int userId, int requestId, CancellationToken ct)
    {
        int unitId = await ActorUnitAsync(userId,ct);
        var item=await _db.WorkRequests.SingleOrDefaultAsync(x=>x.Id==requestId &&
            x.ResponsibleUnitId==unitId && x.SubmittedAt!=null,ct);
        if(item==null) throw new InvalidOperationException("Talep bulunamadı veya bu birime yönlendirilmedi.");
        if(item.Status != WorkRequestStatusEnum.Draft)
            throw new InvalidOperationException("Bu talep artık değerlendirmeye açık değil.");
        return item;
    }

    public async Task AddNoteAsync(int userId,WorkRequestReviewCommand command,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var note=command.Note?.Trim();
        if(string.IsNullOrWhiteSpace(note)) throw new InvalidOperationException("Değerlendirme notu boş olamaz.");
        if(note.Length>1500) throw new InvalidOperationException("Not en çok 1500 karakter olabilir.");
        await using var tx=await _db.Database.BeginTransactionAsync(ct);
        _=await OpenRequestAsync(userId,command.RequestId,ct);
        _db.Set<WorkRequestReviewLog>().Add(new(){WorkRequestId=command.RequestId,
            PerformedByUserId=userId,Action="NoteAdded",Note=note,OccurredAtUtc=DateTime.UtcNow});
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task CancelAsync(int userId,WorkRequestReviewCommand command,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var reason=command.Note?.Trim();
        if(string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("İptal gerekçesi zorunludur.");
        if(reason.Length>1500) throw new InvalidOperationException("İptal gerekçesi en çok 1500 karakter olabilir.");
        await using var tx=await _db.Database.BeginTransactionAsync(ct);
        var item=await OpenRequestAsync(userId,command.RequestId,ct);
        // Concurrency token yoksa eşzamanlı kararları DB seviyesinde koşullu UPDATE ile koru.
        var updated=await _db.WorkRequests.Where(x=>x.Id==item.Id &&
            x.Status==WorkRequestStatusEnum.Draft && x.SubmittedAt!=null)
            .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Status,WorkRequestStatusEnum.Cancelled),ct);
        if(updated!=1) throw new InvalidOperationException("Talep başka bir işlemle güncellenmiş.");
        _db.Set<WorkRequestReviewLog>().Add(new(){WorkRequestId=item.Id,
            PerformedByUserId=userId,Action="Cancelled",Note=reason,OccurredAtUtc=DateTime.UtcNow});
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<WorkRequestReviewLogRow>> LogsAsync(int userId,int requestId,CancellationToken ct=default)
    {
        var unitId=await ActorUnitAsync(userId,ct);
        var allowed=await _db.WorkRequests.AsNoTracking().AnyAsync(x=>x.Id==requestId &&
            x.ResponsibleUnitId==unitId && x.SubmittedAt!=null,ct);
        if(!allowed) throw new InvalidOperationException("Talep bu birime ait değil.");
        return await (from l in _db.Set<WorkRequestReviewLog>().AsNoTracking()
            join u in _db.Users.AsNoTracking() on l.PerformedByUserId equals u.Id
            where l.WorkRequestId==requestId
            orderby l.OccurredAtUtc descending
            select new WorkRequestReviewLogRow{Id=l.Id,Action=l.Action,Note=l.Note,
                Actor=u.FirstName+" "+u.LastName,OccurredAtUtc=l.OccurredAtUtc}).ToListAsync(ct);
    }
}
