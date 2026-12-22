using System;

namespace MaintenanceManagement.Domain.Services;

/// <summary>
/// Gün/Ay/Yıl bakım döngüsü Türkiye yerel takvimi üzerinden hesaplanır.
/// SQL Server tarihleri UTC tutulur; ay sonu 31->28/29 gibi geçişler doğru çalışır.
/// </summary>
public static class PlannedMaintenanceCalendar
{
    public static DateTime Next(DateTime referenceUtc, int count, string unit)
    {
        if (count < 1 || count > 3650) throw new ArgumentOutOfRangeException(nameof(count));
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var utc = DateTime.SpecifyKind(referenceUtc, DateTimeKind.Utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        var localNext = unit switch
        {
            "Day" => local.AddDays(count),
            "Month" => local.AddMonths(count),
            "Year" => local.AddYears(count),
            _ => throw new ArgumentException("Geçersiz periyot birimi.", nameof(unit))
        };
        return TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localNext, DateTimeKind.Unspecified), zone);
    }
}
