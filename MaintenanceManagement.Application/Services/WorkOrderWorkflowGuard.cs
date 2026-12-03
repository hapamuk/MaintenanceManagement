using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using MaintenanceManagement.Application.DTOs.WorkOrders;
using MaintenanceManagement.Domain.Enums;

namespace MaintenanceManagement.Application.Services;

// Veritabanından bağımsız iş kuralları: doğrudan kullanılabilir.
// Role dayalı yetki politikası daha sonra eklenecek olsa bile
// atanmış personel doğrulaması her zaman sunucuda yapılmalıdır.
public static class WorkOrderWorkflowGuard
{
    public static void ValidateConversion(ConvertRequestToWorkOrderDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (dto.WorkRequestId <= 0) throw new ValidationException("Geçerli iş talebi seçiniz.");
        if (dto.TeamId <= 0) throw new ValidationException("Takım seçiniz.");
        if (dto.AssignedUserIds is null || dto.AssignedUserIds.Count == 0)
            throw new ValidationException("En az bir takım personeli seçiniz.");
        if (dto.AssignedUserIds.Any(x => x <= 0) || dto.AssignedUserIds.Distinct().Count() != dto.AssignedUserIds.Count)
            throw new ValidationException("Personel listesinde hatalı veya tekrarlı kayıt var.");
        if (dto.PlannedStartUtc.HasValue && dto.PlannedEndUtc.HasValue && dto.PlannedEndUtc < dto.PlannedStartUtc)
            throw new ValidationException("Planlanan bitiş başlangıçtan önce olamaz.");
    }

    public static void EnsureStartAllowed(WorkStatusEnum status, bool assignedToActor)
    {
        if (!assignedToActor) throw new UnauthorizedAccessException("Bu iş emri size atanmamış.");
        if (status != WorkStatusEnum.New)
            throw new ValidationException("Yalnızca yeni iş emri başlatılabilir.");
    }

    public static void ValidateHours(WorkOrderWorkEntryDto dto, bool assignedToActor)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (!assignedToActor) throw new UnauthorizedAccessException("Bu iş emrine çalışma kaydı giremezsiniz.");
        if (dto.WorkOrderId <= 0 || dto.TeamMemberUserId <= 0)
            throw new ValidationException("Geçerli iş emri ve personel gereklidir.");
        if (dto.Hours <= 0 || dto.Hours > 24)
            throw new ValidationException("Tek çalışma kaydı 0 ile 24 saat arasında olmalıdır.");
    }

    public static void ValidateMaterial(WorkOrderMaterialUsageDto dto, bool assignedToActor)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (!assignedToActor) throw new UnauthorizedAccessException("Bu iş emrine malzeme ekleyemezsiniz.");
        if (dto.WorkOrderId <= 0 || dto.WarehouseId <= 0 || dto.MaterialId <= 0 || dto.Quantity <= 0)
            throw new ValidationException("Ambar, malzeme ve sıfırdan büyük miktar seçiniz.");
        // Stok yeterliliği, ambar-organizasyon kapsamı ve ölçü birimi
        // veritabanına karşı transactional olarak ayrıca doğrulanmalıdır.
    }

    public static void ValidateCompletion(CompleteWorkOrderDto dto, bool assignedToActor, WorkStatusEnum status)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (!assignedToActor) throw new UnauthorizedAccessException("Bu iş emrini tamamlamaya gönderemezsiniz.");
        if (status != WorkStatusEnum.InProgress)
            throw new ValidationException("Yalnızca devam eden iş emri onaya gönderilebilir.");
        if (dto.WorkFailureReasonId <= 0 || dto.WorkResolutionResultId <= 0)
            throw new ValidationException("Arıza sebebi ve sonuç kodu zorunludur.");
        if (string.IsNullOrWhiteSpace(dto.Explanation))
            throw new ValidationException("Yapılan iş açıklaması zorunludur.");
        // Kodların ilgili iş türü-alt türüyle eşleşmesi veritabanında kontrol edilmeli.
    }
}
