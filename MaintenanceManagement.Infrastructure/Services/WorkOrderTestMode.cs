using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// Geliştirme ortamında rol ve ambar personel izinleri tanımlanmadan
/// iş emri uçtan uca test edilebilsin. Production ortamında daima kapalıdır.
/// Kimlik doğrulama, iş emrine atama, durum ve veri bütünlüğü kontrolleri korunur.
/// </summary>
public static class WorkOrderTestMode
{
    public static bool AssumeAdmin(IHostEnvironment host, IConfiguration configuration) =>
        host.IsDevelopment() &&
        configuration.GetValue<bool?>("WorkOrderTestMode:AssumeAdmin") != false;
}
