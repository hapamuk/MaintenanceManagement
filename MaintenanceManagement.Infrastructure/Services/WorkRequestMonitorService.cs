using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Data;
using MaintenanceManagement.Domain.Enums;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class WorkRequestMonitorService : IWorkRequestMonitorService
{
    private readonly ApplicationDbContext _db;
    public WorkRequestMonitorService(ApplicationDbContext db) => _db = db;

    private async Task<(int UnitId, string Name)> GetUnitAsync(int userId, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => new { x.PrimaryUnitId, Name = x.PrimaryUnit.Name })
            .SingleOrDefaultAsync(ct);
        if (user is null || user.PrimaryUnitId <= 0)
            throw new InvalidOperationException("Aktif kullanıcı ve ana birimi bulunamadı.");
        return (user.PrimaryUnitId, user.Name);
    }

    // Unit.ParentUnitId üzerinden tüm alt seviye birimler; döngüye karşı visited seti.
    private async Task<HashSet<int>> GetDescendantsAsync(int parentUnitId, CancellationToken ct)
    {
        var units = await _db.Units.AsNoTracking()
            .Select(x => new { x.Id, x.ParentUnitId }).ToListAsync(ct);
        var children = units.ToLookup(x => x.ParentUnitId);
        var visited = new HashSet<int> { parentUnitId };
        var result = new HashSet<int>();
        var pending = new Queue<int>();
        pending.Enqueue(parentUnitId);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            foreach (var node in children[current])
                if (visited.Add(node.Id))
                {
                    result.Add(node.Id);
                    pending.Enqueue(node.Id);
                }
        }
        return result;
    }

    private static string DisplayStatus(WorkRequestStatusEnum status, bool submitted)
        => status switch
        {
            WorkRequestStatusEnum.Draft when !submitted => "Taslak",
            WorkRequestStatusEnum.Draft => "Yeni",
            WorkRequestStatusEnum.ConvertedToWorkOrder => "İş Emrine Dönüştürüldü",
            WorkRequestStatusEnum.Cancelled => "İptal Edildi",
            WorkRequestStatusEnum.Rejected => "Reddedildi",
            _ => status.ToString()
        };

    public async Task<WorkRequestMonitorPage> GetPageAsync(int userId, WorkRequestMonitorFilter filter, CancellationToken ct = default)
    {
        filter ??= new WorkRequestMonitorFilter();
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = filter.PageSize is 10 or 20 or 50 ? filter.PageSize : 20;
        filter.Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        if (filter.Search?.Length > 100) filter.Search = filter.Search[..100];
        filter.Scope = filter.Scope is "unit" or "children" ? filter.Scope : "mine";
        var (unitId, unitName) = await GetUnitAsync(userId, ct);
        var descendantIds = filter.Scope == "children"
            ? (await GetDescendantsAsync(unitId, ct)).ToArray() : Array.Empty<int>();

        var source = _db.WorkRequests.AsNoTracking().AsQueryable();
        var baseQuery = filter.Scope switch
        {
            "unit" => source.Where(x => x.ResponsibleUnitId == unitId && x.SubmittedAt != null),
            "children" => source.Where(x => descendantIds.Contains(x.ResponsibleUnitId) && x.SubmittedAt != null),
            _ => source.Where(x => x.RequestedByUserId == userId)
        };
        // Sayılar kapsama özeldir; metin ve durum filtresinden etkilenmez.
        var scopeTotal = await baseQuery.CountAsync(ct);
        var newCount = await baseQuery.CountAsync(x => x.Status == WorkRequestStatusEnum.Draft && x.SubmittedAt != null, ct);
        var convertedCount = await baseQuery.CountAsync(x => x.Status == WorkRequestStatusEnum.ConvertedToWorkOrder, ct);
        var closedCount = await baseQuery.CountAsync(x => x.Status == WorkRequestStatusEnum.Cancelled || x.Status == WorkRequestStatusEnum.Rejected, ct);
        var query = baseQuery;
        switch (filter.Status)
        {
            case "new": query = query.Where(x => x.Status == WorkRequestStatusEnum.Draft && x.SubmittedAt != null); break;
            case "draft": query = query.Where(x => x.Status == WorkRequestStatusEnum.Draft && x.SubmittedAt == null); break;
            case "converted": query = query.Where(x => x.Status == WorkRequestStatusEnum.ConvertedToWorkOrder); break;
            case "closed": query = query.Where(x => x.Status == WorkRequestStatusEnum.Cancelled || x.Status == WorkRequestStatusEnum.Rejected); break;
            default: filter.Status = null; break;
        }
        if (filter.Scope != "mine" && filter.Status == "draft")
        {
            // Diğer birimlerin gönderilmemiş taslakları hiçbir koşulda görünmez.
            query = query.Where(x => false);
        }
        if (filter.Search is { Length: > 0 } term)
            query = query.Where(x => x.RequestNumber.Contains(term) || x.Title.Contains(term)
                || x.Description.Contains(term) || x.WorkSubType.Name.Contains(term)
                || x.ResponsibleUnit.Name.Contains(term) || x.RequesterUnit.Name.Contains(term)
                || x.WorkSubType.WorkType.Name.Contains(term));
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)filter.PageSize));
        filter.Page = Math.Min(filter.Page, pages);
        var raw = await query.OrderByDescending(x => x.RequestDate).ThenByDescending(x => x.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(x => new
            {
                x.Id, Number = x.RequestNumber,
                RequesterUnit = x.RequesterUnit.Name, ResponsibleUnit = x.ResponsibleUnit.Name,
                WorkType = x.WorkSubType.WorkType.Name, WorkSubType = x.WorkSubType.Name,
                Location = x.SiteLocation == null ? null : x.SiteLocation.Name,
                Asset = x.Asset == null ? null : x.Asset.Name,
                Barcode = x.Asset == null ? null : x.Asset.BarcodeNumber,
                x.Status, x.SubmittedAt, x.ResponsibleUnitId, RequestedAt = x.RequestDate
            }).ToListAsync(ct);
        var ids = raw.Select(x => x.Id).ToList();
        var points = await _db.WorkRequestGeoPoints.AsNoTracking()
            .Where(x => ids.Contains(x.WorkRequestId))
            .Select(x => new { x.WorkRequestId, x.Description }).ToListAsync(ct);
        var geoById = points.GroupBy(x => x.WorkRequestId)
            .ToDictionary(g => g.Key, g => g.First().Description);
        var orderNumbers = await _db.WorkOrders.AsNoTracking()
            .Where(x => x.WorkRequestId.HasValue && ids.Contains(x.WorkRequestId.Value))
            .Select(x => new { x.WorkRequestId, x.WorkOrderNumber }).ToListAsync(ct);
        var orderByRequest = orderNumbers.Where(x => x.WorkRequestId.HasValue)
            .GroupBy(x => x.WorkRequestId!.Value).ToDictionary(x => x.Key, x => x.First().WorkOrderNumber);
        return new WorkRequestMonitorPage
        {
            Filter = filter, UnitName = unitName, Total = total, ScopeTotal = scopeTotal,
            NewCount = newCount, ConvertedCount = convertedCount, ClosedCount = closedCount,
            TotalPages = pages,
            Items = raw.Select(x => new WorkRequestMonitorRow
            {
                Id=x.Id, Number=x.Number, RequesterUnit=x.RequesterUnit,
                ResponsibleUnit=x.ResponsibleUnit, WorkType=x.WorkType, WorkSubType=x.WorkSubType,
                Location = x.Location ?? (geoById.TryGetValue(x.Id, out var description) && !string.IsNullOrWhiteSpace(description)
                    ? description! : "Belirtilmedi"), Asset=x.Asset, Barcode=x.Barcode,
                Status = DisplayStatus(x.Status, x.SubmittedAt.HasValue),
                CanEvaluate = x.ResponsibleUnitId == unitId && x.SubmittedAt.HasValue && x.Status == WorkRequestStatusEnum.Draft,
                WorkOrderNumber = orderByRequest.GetValueOrDefault(x.Id), RequestedAt=x.RequestedAt
            }).ToList()
        };
    }

    public async Task<WorkRequestMonitorDetails?> GetDetailsAsync(int userId, int id, CancellationToken ct = default)
    {
        var (unitId, _) = await GetUnitAsync(userId, ct);
        var descendants = (await GetDescendantsAsync(unitId, ct)).ToArray();
        var x = await _db.WorkRequests.AsNoTracking()
            .Where(x => x.Id == id &&
                (x.RequestedByUserId == userId ||
                 (x.SubmittedAt != null && (x.ResponsibleUnitId == unitId || descendants.Contains(x.ResponsibleUnitId)))))
            .Select(x => new
            {
                x.Id, Number=x.RequestNumber, x.Description, x.RequestDate, x.SubmittedAt,
                x.RequestedByUserId, x.ResponsibleUnitId,
                RequesterName=x.RequestedByUser.FirstName + " " + x.RequestedByUser.LastName,
                RequesterUnit=x.RequesterUnit.Name, ResponsibleUnit=x.ResponsibleUnit.Name,
                WorkType=x.WorkSubType.WorkType.Name, WorkSubType=x.WorkSubType.Name,
                Location=x.SiteLocation==null?null:x.SiteLocation.Name,
                Asset=x.Asset==null?null:x.Asset.Name,
                Barcode=x.Asset==null?null:x.Asset.BarcodeNumber,
                x.Status
            }).SingleOrDefaultAsync(ct);
        if (x == null) return null;
        var geo = await _db.WorkRequestGeoPoints.AsNoTracking()
            .Where(p => p.WorkRequestId==id).Select(p => p.Description).FirstOrDefaultAsync(ct);
        var order = await _db.WorkOrders.AsNoTracking().Where(o => o.WorkRequestId == id)
            .Select(o => new { o.Id, o.WorkOrderNumber, o.CreatedAt }).FirstOrDefaultAsync(ct);
        var actionRows = await _db.WorkRequestActions.AsNoTracking()
            .Where(a => a.WorkRequestId == id)
            .OrderBy(a => a.PerformedAt)
            .Select(a => new { a.ActionType, a.PerformedAt, a.Description,
                Actor = a.PerformedByUser.FirstName + " " + a.PerformedByUser.LastName })
            .ToListAsync(ct);
        var timeline = new List<WorkRequestMonitorEvent> {
            new() { Label = "Talep oluşturuldu", Description = "Talep kaydı açıldı.", Date = x.RequestDate }
        };
        // Gönderim bilgisi talebin durumunda tutulur; süreçte ayrıca gösterilmez.
        // Talep oluşturuldu adımı başlangıç hareketi olarak yeterlidir.
        foreach (var a in actionRows.Where(a => a.ActionType != WorkRequestActionTypeEnum.Submitted))
            timeline.Add(new WorkRequestMonitorEvent {
                Date = a.PerformedAt,
                Label = a.ActionType switch {
                    WorkRequestActionTypeEnum.Converted => "İş emrine dönüştürüldü",
                    WorkRequestActionTypeEnum.Cancelled => "Talep iptal edildi",
                    WorkRequestActionTypeEnum.Rejected => "Talep reddedildi",
                    _ => "Talep işlemi"
                },
                Description = (string.IsNullOrWhiteSpace(a.Actor) ? "" : a.Actor + " · ") + (a.Description ?? "")
            });
        // V16 değerlendirme notları ayrı tabloda saklanır. Tablo henüz kurulmamışsa
        // eski taleplerin detay görüntülemesini bozmaz; tablo varsa gerçek notları okur.
        if (_db.Database.IsSqlServer())
        {
            var connection = _db.Database.GetDbConnection();
            var openedHere = connection.State != ConnectionState.Open;
            if (openedHere) await connection.OpenAsync(ct);
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"IF OBJECT_ID(N'dbo.WorkRequestReviewLogs', N'U') IS NOT NULL
                    SELECT l.Action, l.Note, l.OccurredAtUtc,
                           COALESCE(u.FirstName, N'') + N' ' + COALESCE(u.LastName, N'')
                    FROM dbo.WorkRequestReviewLogs AS l
                    LEFT JOIN dbo.Users AS u ON u.Id = l.PerformedByUserId
                    WHERE l.WorkRequestId = @requestId ORDER BY l.OccurredAtUtc";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@requestId";
                parameter.Value = id;
                command.Parameters.Add(parameter);
                await using var reader = await command.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var action = reader.IsDBNull(0) ? "" : reader.GetString(0);
                    var note = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    var at = reader.GetDateTime(2);
                    var actorName = reader.IsDBNull(3) ? "" : reader.GetString(3).Trim();
                    timeline.Add(new WorkRequestMonitorEvent
                    {
                        Label = action == "NoteAdded" ? "Değerlendirme notu" :
                            action == "Cancelled" ? "Talep iptal edildi" : "Değerlendirme işlemi",
                        Date = at,
                        Description = (actorName.Length > 0 ? actorName + " · " : "") + note
                    });
                }
            }
            finally { if (openedHere) await connection.CloseAsync(); }
        }
        if (order is not null) {
            var converted = timeline.FirstOrDefault(a => a.Label == "İş emrine dönüştürüldü");
            if (converted is null) timeline.Add(new WorkRequestMonitorEvent {
                Label = "İş emrine dönüştürüldü", Date = order.CreatedAt,
                Description = "Oluşan İş Emri: " + order.WorkOrderNumber
            });
            else if (!converted.Description.Contains(order.WorkOrderNumber, StringComparison.OrdinalIgnoreCase))
                converted.Description = "Oluşan İş Emri: " + order.WorkOrderNumber + " · " + converted.Description;
        }
        timeline = timeline.OrderBy(a => a.Date).ToList();
        var canEvaluate = x.ResponsibleUnitId == unitId && x.SubmittedAt.HasValue
            && x.Status == WorkRequestStatusEnum.Draft;
        return new WorkRequestMonitorDetails
        {
            RequesterName=x.RequesterName, Description=x.Description, SubmittedAt=x.SubmittedAt,
            IsOwner=x.RequestedByUserId == userId, CanEvaluate=canEvaluate,
            WorkOrderId=order?.Id, Timeline=timeline,
            Request=new WorkRequestMonitorRow
            {
                Id=x.Id, Number=x.Number, RequestedAt=x.RequestDate, RequesterUnit=x.RequesterUnit,
                ResponsibleUnit=x.ResponsibleUnit, WorkType=x.WorkType, WorkSubType=x.WorkSubType,
                Location=x.Location ?? (!string.IsNullOrWhiteSpace(geo)?geo:"Belirtilmedi"),
                Asset=x.Asset, Barcode=x.Barcode,
                Status=DisplayStatus(x.Status, x.SubmittedAt.HasValue),
                CanEvaluate=canEvaluate, WorkOrderNumber=order?.WorkOrderNumber
            }
        };
    }
}
