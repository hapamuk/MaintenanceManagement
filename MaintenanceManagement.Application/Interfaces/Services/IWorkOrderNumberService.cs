using System;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.Application.Interfaces.Services;

public interface IWorkOrderNumberService
{
    // Sadece yeni kayıt henüz Id almamışken kullanılır.
    Task<string> NextAsync(CancellationToken cancellationToken = default);

    // Kayıt Id aldıktan sonra kalıcı ve tekil numarayı yazar.
    Task<string> FinalizeAsync(int workOrderId, CancellationToken cancellationToken = default);
}
