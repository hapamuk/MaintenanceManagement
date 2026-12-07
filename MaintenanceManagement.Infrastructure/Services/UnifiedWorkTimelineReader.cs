using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

// İş Talebi ve İş Emri detayları AYNI kaynaktan kronolojik olay okur.
// DTO'lara ve DB şemasına dokunmaz; olay üretmez, mevcut kayıtları gösterir.
internal sealed class UnifiedWorkTimelineReader
{
    private readonly ApplicationDbContext _db;
    public UnifiedWorkTimelineReader(ApplicationDbContext db) => _db = db;

    internal sealed class Entry
    {
        public DateTime Date { get; init; }
        public string Title { get; init; } = "";
        public string Description { get; init; } = "";
        public int Rank { get; init; }
    }

    // Eski hareket açıklamalarındaki alanları sadece görüntüleme sırasında
    // okunabilir satırlara ayırır; veritabanındaki geçmiş metinleri değiştirmez.
    private static string FormatConversionDescription(string? description)
    {
        var text = (description ?? "").Trim();
        text = Regex.Replace(text, @"\s*Oluşan İş Emri\s*:\s*", "\nOluşan İş Emri: ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s*Takım\s*:\s*", "\nTakım: ", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\s*Not\s*:\s*", "\nNot: ", RegexOptions.IgnoreCase);
        // Önceki açıklamanın noktalama işareti alanlar arasında kalmasın.
        text = Regex.Replace(text, @"\.(?=\n)", "");
        return text.Trim();
    }

    public async Task<List<Entry>> ReadAsync(int? requestId, int? orderId, CancellationToken ct = default)
    {
        var items = new List<Entry>();
        if (requestId is > 0)
        {
            var request = await _db.WorkRequests.AsNoTracking()
                .Where(x => x.Id == requestId.Value)
                .Select(x => new { x.RequestDate }).SingleOrDefaultAsync(ct);
            if (request != null)
                items.Add(new Entry { Date = request.RequestDate, Title = "Talep oluşturuldu", Description = "", Rank = 0 });

            var actions = await _db.WorkRequestActions.AsNoTracking()
                .Where(x => x.WorkRequestId == requestId.Value && x.ActionType != WorkRequestActionTypeEnum.Submitted)
                .OrderBy(x => x.PerformedAt)
                .Select(x => new { x.ActionType, x.PerformedAt, x.Description,
                    Actor = x.PerformedByUser.FirstName + " " + x.PerformedByUser.LastName })
                .ToListAsync(ct);
            foreach (var a in actions)
            {
                var title = a.ActionType switch
                {
                    WorkRequestActionTypeEnum.Converted => "İş emrine dönüştürüldü",
                    WorkRequestActionTypeEnum.Rejected => "Talep reddedildi",
                    WorkRequestActionTypeEnum.Cancelled => "Talep iptal edildi",
                    _ => "Talep işlemi"
                };
                items.Add(new Entry { Date = a.PerformedAt, Title = title,
                    Description = (a.Actor ?? "").Trim() + " · " + (a.ActionType == WorkRequestActionTypeEnum.Converted ? FormatConversionDescription(a.Description) : a.Description ?? ""), Rank = 1 });
            }
        }

        if (orderId is > 0)
        {
            var order = await _db.WorkOrders.AsNoTracking()
                .Where(x => x.Id == orderId.Value)
                .Select(x => new { x.CreatedAt, x.WorkOrderNumber, x.WorkRequestId }).SingleOrDefaultAsync(ct);
            if (order != null)
            {
                if (order.WorkRequestId.HasValue)
                {
                    // Talep aksiyonu kayıtlıysa çoğaltma; yoksa iş emrinden tamamla.
                    var conversion = items.FirstOrDefault(x => x.Title == "İş emrine dönüştürüldü");
                    if (conversion == null)
                        items.Add(new Entry { Date = order.CreatedAt, Title = "İş emrine dönüştürüldü",
                            Description = "Oluşan İş Emri: " + order.WorkOrderNumber, Rank = 1 });
                    else if (!conversion.Description.Contains(order.WorkOrderNumber, StringComparison.OrdinalIgnoreCase))
                    {
                        items.Remove(conversion);
                        items.Add(new Entry { Date = conversion.Date, Title = conversion.Title,
                            Description = conversion.Description + "\nOluşan İş Emri: " + order.WorkOrderNumber, Rank = conversion.Rank });
                    }
                }
                else
                    items.Add(new Entry { Date = order.CreatedAt, Title = "İş emri oluşturuldu",
                        Description = "İş emri: " + order.WorkOrderNumber, Rank = 0 });
            }

            // Pasif / bırakılmış görevlilerin geçmiş atamaları da görünür.
            var assignments = await _db.WorkOrderPersonnels.AsNoTracking()
                .Where(x => x.WorkOrderId == orderId.Value)
                .OrderBy(x => x.AssignedAt)
                .Select(x => new { x.AssignedAt, x.ReleasedAt,
                    Name = x.TeamMember.User.FirstName + " " + x.TeamMember.User.LastName })
                .ToListAsync(ct);
            foreach (var a in assignments)
            {
                items.Add(new Entry { Date = a.AssignedAt, Title = "Personele atandı",
                    Description = a.Name.Trim(), Rank = 2 });
                if (a.ReleasedAt.HasValue)
                    items.Add(new Entry { Date = a.ReleasedAt.Value, Title = "Personel görevi sonlandırıldı",
                        Description = a.Name.Trim(), Rank = 2 });
            }

            var statuses = await _db.WorkOrderStatusHistories.AsNoTracking()
                .Where(x => x.WorkOrderId == orderId.Value)
                .OrderBy(x => x.ChangedAt)
                .Select(x => new { x.PreviousStatus, x.NewStatus, x.ChangedAt, x.Description,
                    Actor = x.ChangedByUser.FirstName + " " + x.ChangedByUser.LastName })
                .ToListAsync(ct);
            foreach (var s in statuses)
            {
                // New kaydı, doğrudan oluşturulmada yukarıdaki kayıtla; talepten
                // dönüşümde ise dönüşüm kaydıyla aynı olayı anlatır.
                if (s.NewStatus == WorkStatusEnum.New) continue;
                var title = s.NewStatus switch
                {
                    WorkStatusEnum.InProgress when s.PreviousStatus == WorkStatusEnum.PendingApproval => "Geri çevrildi",
                    WorkStatusEnum.InProgress => "İşe başlandı",
                    WorkStatusEnum.PendingApproval => "Onaya gönderildi (Onay bekliyor)",
                    WorkStatusEnum.Completed => "Onaylandı",
                    WorkStatusEnum.Cancelled => "İptal edildi",
                    _ => "İş emri durumu değişti"
                };
                items.Add(new Entry { Date = s.ChangedAt, Title = title,
                    Description = (s.Actor ?? "").Trim() + (string.IsNullOrWhiteSpace(s.Description) ? "" : " · " + s.Description), Rank = 3 });
            }
            // Saha işlem kayıtları (saat, belge, malzeme, demirbaş, tanı)
            // kendi modül geçmişlerinde tutulur; ana süreç çizelgesine eklenmez.

        }
        return items.OrderBy(x => x.Date).ThenBy(x => x.Rank).ToList();
    }
}
