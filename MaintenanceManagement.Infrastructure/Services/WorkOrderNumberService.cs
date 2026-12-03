using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// Şema değişikliği olmadan ID tabanlı numaralandırma.
/// NextAsync sadece benzersiz geçici anahtar üretir.
/// FinalizeAsync, veritabanınca atanan WorkOrder.Id ile nihai numarayı yazar.
/// </summary>
public sealed class WorkOrderNumberService : IWorkOrderNumberService
{
    private readonly ApplicationDbContext _db;
    public WorkOrderNumberService(ApplicationDbContext db) => _db = db;

    public Task<string> NextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult("ISE-TMP-" + Guid.NewGuid().ToString("N").ToUpperInvariant());
    }

    public async Task<string> FinalizeAsync(int workOrderId, CancellationToken cancellationToken = default)
    {
        if (workOrderId <= 0)
            throw new ArgumentOutOfRangeException(nameof(workOrderId));

        var order = await _db.WorkOrders.SingleOrDefaultAsync(x => x.Id == workOrderId, cancellationToken)
            ?? throw new InvalidOperationException("İş emri bulunamadı.");

        // Daha önce atanmış nihai numaralar asla değiştirilmez.
        if (!order.WorkOrderNumber.StartsWith("ISE-TMP-", StringComparison.Ordinal))
            return order.WorkOrderNumber;

        // Yılı ilk kayıt sırasında üretilen geçici koda gömmüyoruz;
        // finalizasyon aynı işlem akışında ve oluşturma tarihinde yapılır.
        var year = DateTime.UtcNow.Year;
        var candidate = $"ISE-{year}-{workOrderId:D6}";

        // Eski kayıtlarda aynı biçim kullanılmışsa sessizce üstüne yazma.
        if (await _db.WorkOrders.AsNoTracking().AnyAsync(
                x => x.Id != workOrderId && x.WorkOrderNumber == candidate, cancellationToken))
            throw new InvalidOperationException(
                $"{candidate} numarası önceden kullanılmış. İşlem yönetici tarafından incelenmelidir.");

        order.WorkOrderNumber = candidate;
        await _db.SaveChangesAsync(cancellationToken);
        return candidate;
    }
}
