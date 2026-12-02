using MaintenanceManagement.Application.DTOs.WorkRequests;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// İş talebi servis uygulaması. V6'da rol bazlı yetki kontrolleri ertelenmiştir.
/// Organizasyon/iş türü/alt tür eşleşmeleri, kullanıcı kimliği ve birim yönlendirmesi korunur.
/// </summary>
public sealed class WorkRequestPortalService : IWorkRequestPortalService
{
    private readonly ApplicationDbContext _db;
    public WorkRequestPortalService(ApplicationDbContext db) => _db = db;

    public async Task<PortalOptions> GetOptionsAsync(int userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, ct)
                   ?? throw new InvalidOperationException("Aktif kullanıcı bulunamadı.");
        // V6: Rol/yetki kapsamı henüz uygulanmıyor.
        // Organizasyon, iş türü ve alt tür seçenekleri yalnızca aktif eşleştirmelerden gelir.
        var primaryPairs = await _db.WorkSubTypes.AsNoTracking()
            .Where(x => x.IsActive && x.WorkType.IsActive)
            .Select(x => new { TypeId = x.WorkTypeId, SubId = x.Id })
            .ToListAsync(ct);
        var extraPairs = await _db.WorkTypeSubTypeLinks.AsNoTracking()
            .Where(x => x.IsActive && x.WorkType.IsActive && x.WorkSubType.IsActive)
            .Select(x => new { TypeId = x.WorkTypeId, SubId = x.WorkSubTypeId })
            .ToListAsync(ct);
        var typePairs = primaryPairs.Concat(extraPairs).Distinct().ToList();
        // Aktif organizasyon + iş türü + iş alt türü eşleşmeleri zorunludur.
        // Rol ve kapsam filtreleri ileride ayrı bir aşamada eklenecektir.
        var activeRoutes = await _db.WorkSubTypeUnitRoutes.AsNoTracking()
            .Where(x => x.IsActive && x.Unit.IsActive && x.WorkSubType.IsActive)
            .Select(x => new { x.UnitId, x.WorkSubTypeId })
            .ToListAsync(ct);
        var activeUnitTypes = await _db.UnitWorkTypes.AsNoTracking()
            .Where(x => x.IsActive && x.Unit.IsActive && x.WorkType.IsActive)
            .Select(x => new { x.UnitId, x.WorkTypeId }).ToListAsync(ct);
        var eligible = (from r in activeRoutes
                        join p in typePairs on r.WorkSubTypeId equals p.SubId
                        where activeUnitTypes.Any(u => u.UnitId == r.UnitId && u.WorkTypeId == p.TypeId)
                        select new { r.UnitId, r.WorkSubTypeId, WorkTypeId = p.TypeId })
                        .Distinct().ToList();
        var unitIds = eligible.Select(x => x.UnitId).Distinct().ToList();
        var subtypeIds = eligible.Select(x => x.WorkSubTypeId).Distinct().ToList();
        var typeIds = eligible.Select(x => x.WorkTypeId).Distinct().ToList();
        var options = new PortalOptions
        {
            Units = await _db.Units.AsNoTracking().Where(x => x.IsActive && unitIds.Contains(x.Id))
                .OrderBy(x => x.Name).Select(x => new PortalOption { Id=x.Id, Name=x.Name, ParentId=x.ParentUnitId ?? 0 }).ToListAsync(ct),
            Types = await _db.WorkTypes.AsNoTracking().Where(x => typeIds.Contains(x.Id))
                .OrderBy(x => x.Name).Select(x => new PortalOption { Id=x.Id, Name=x.Name }).ToListAsync(ct),
            SubTypes = await _db.WorkSubTypes.AsNoTracking().Where(x => subtypeIds.Contains(x.Id))
                .OrderBy(x => x.Name).Select(x => new PortalOption { Id=x.Id, Name=x.Name, ParentId=x.WorkTypeId }).ToListAsync(ct),
            Routes = eligible.Select(x => new PortalPair { LeftId=x.UnitId, RightId=x.WorkSubTypeId }).DistinctBy(x => (x.LeftId, x.RightId)).ToList(),
            TypeSubTypeLinks = eligible.Select(x => new PortalPair { LeftId=x.WorkTypeId, RightId=x.WorkSubTypeId }).DistinctBy(x => (x.LeftId, x.RightId)).ToList(),
            EligibleTriples = eligible.Select(x => new PortalRouteTriple { UnitId=x.UnitId, TypeId=x.WorkTypeId, SubTypeId=x.WorkSubTypeId }).ToList(),
            Locations = (await _db.SiteLocations.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.Latitude, x.Longitude }).ToListAsync(ct))
                .Select(x => new PortalOption { Id=x.Id, Name=x.Name, Latitude=Convert.ToDecimal(x.Latitude), Longitude=Convert.ToDecimal(x.Longitude) }).ToList(),
            Assets = await _db.Assets.AsNoTracking()
                .OrderBy(x => x.Name).Select(x => new PortalOption { Id=x.Id, Name=x.Name, Barcode=x.BarcodeNumber, ParentId=x.SiteLocationId ?? 0 }).ToListAsync(ct)
        };
        return options;
    }

    public async Task<int> CreateAsync(int userId, CreatePortalRequest dto, CancellationToken ct = default)
    {
        if (dto == null) throw new ArgumentNullException(nameof(dto));
        var user = await _db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, ct)
                   ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");
        if (string.IsNullOrWhiteSpace(dto.Description) || dto.Description.Trim().Length < 10)
            throw new InvalidOperationException("Açıklama en az 10 karakter olmalıdır.");
        var opt = await GetOptionsAsync(userId, ct);
        if (!opt.EligibleTriples.Any(x => x.UnitId == dto.ResponsibleUnitId &&
                                       x.TypeId == dto.WorkTypeId && x.SubTypeId == dto.WorkSubTypeId))
            throw new InvalidOperationException("Seçilen organizasyon, iş türü ve iş alt türü arasında aktif eşleştirme bulunmuyor.");
        // V6: Kullanıcının rolü/rol kapsamı kayıt sırasında da sorgulanmaz.
        // Eşleştirme ve veri geçerliliği kontrolü ise korunur.
        if (dto.AssetId.HasValue && !opt.Assets.Any(x => x.Id == dto.AssetId.Value))
            throw new InvalidOperationException("Seçilen demirbaş geçersiz.");
        if (dto.SiteLocationId.HasValue && !opt.Locations.Any(x => x.Id == dto.SiteLocationId.Value))
            throw new InvalidOperationException("Seçilen konum geçersiz.");
        // Kayıtlı ve serbest lokasyon aynı talepte bir arada seçilemez.
        bool hasLat = dto.Latitude.HasValue;
        bool hasLng = dto.Longitude.HasValue;
        if (hasLat != hasLng)
            throw new InvalidOperationException("Serbest konum için enlem ve boylam birlikte gereklidir.");
        if (dto.SiteLocationId.HasValue && hasLat)
            throw new InvalidOperationException("Kayıtlı konum veya serbest konumdan yalnızca birini seçiniz.");
        if (dto.LocationDescription?.Length > 500)
            throw new InvalidOperationException("Konum açıklaması en fazla 500 karakter olabilir.");
        var subtypeName = opt.SubTypes.First(x => x.Id == dto.WorkSubTypeId).Name;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var item = new WorkRequest
        {
            RequestNumber = "TMP-" + Guid.NewGuid().ToString("N"),
            Title = subtypeName, Description = dto.Description.Trim(),
            RequesterUnitId = user.PrimaryUnitId,
            ResponsibleUnitId = dto.ResponsibleUnitId,
            RequestedByUserId = userId,
            WorkSubTypeId = dto.WorkSubTypeId,
            AssetId = dto.AssetId, SiteLocationId = dto.SiteLocationId,
            Status = WorkRequestStatusEnum.Draft,
            RequestDate = DateTime.UtcNow,
            SubmittedAt = dto.SaveAsDraft ? null : DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        _db.WorkRequests.Add(item);
        await _db.SaveChangesAsync(ct);
        if (hasLat && hasLng)
        {
            _db.Set<WorkRequestGeoPoint>().Add(new WorkRequestGeoPoint
            {
                WorkRequestId = item.Id,
                Latitude = dto.Latitude!.Value,
                Longitude = dto.Longitude!.Value,
                Description = dto.LocationDescription?.Trim()
            });
        }
        item.RequestNumber = $"TLP-{DateTime.UtcNow:yyyy}-{item.Id:D6}";
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return item.Id;
    }

    public async Task<IReadOnlyList<PortalRequestRow>> MyRequestsAsync(int userId, CancellationToken ct = default)
        => await Query().Where(x => x.RequestedByUserId == userId)
            .OrderByDescending(x => x.RequestDate)
            .Select(x => new PortalRequestRow {
                Id=x.Id, Number=x.RequestNumber, Title=x.Title, UnitName=x.ResponsibleUnit.Name,
                SubTypeName=x.WorkSubType.Name, TypeName=x.WorkSubType.WorkType.Name,
                IsSubmitted=x.SubmittedAt != null, Status=x.Status.ToString(), Date=x.RequestDate
            }).Take(200).ToListAsync(ct);

    public async Task<IReadOnlyList<PortalRequestRow>> IncomingAsync(int userId, CancellationToken ct = default)
    {
        // Geçici V6 kuralı: Gelen talepler oturum açmış kullanıcının ANA birimine gelir.
        // UserUnitRole / rol kapsamı sorgulanmaz. Çoklu birim yetkilendirmesi son aşamada ele alınacak.
        var unitId = await _db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => x.PrimaryUnitId)
            .SingleOrDefaultAsync(ct);
        if (unitId <= 0)
            throw new InvalidOperationException("Aktif kullanıcıya ait ana birim bulunamadı.");

        // Yalnızca gönderilen talepler; taslaklar karşı birimin listesine düşmez.
        // Sonradan durumu değişen talepler de geçmişte görüntülenebilir.
        return await Query()
            .Where(x => x.ResponsibleUnitId == unitId && x.SubmittedAt != null)
            .OrderByDescending(x => x.RequestDate)
            .Select(x => new PortalRequestRow
            {
                Id = x.Id,
                Number = x.RequestNumber,
                Title = x.Title,
                UnitName = x.ResponsibleUnit.Name,
                SubTypeName = x.WorkSubType.Name,
                TypeName = x.WorkSubType.WorkType.Name,
                IsSubmitted = x.SubmittedAt != null,
                Status = x.Status.ToString(),
                Date = x.RequestDate
            })
            .Take(200)
            .ToListAsync(ct);
    }

    public async Task<PortalRequestDetails?> DetailsAsync(int userId, int id, CancellationToken ct = default)
    {
        var unitId = await _db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => x.PrimaryUnitId)
            .SingleOrDefaultAsync(ct);
        if (unitId <= 0)
            throw new InvalidOperationException("Aktif kullanıcıya ait ana birim bulunamadı.");

        // Rol bazlı kontrol ertelendi; ancak başka birime ait talepler herkese açılmaz.
        // Talep sahibi veya gönderilmiş talebin sorumlu ana birimindeki kullanıcı görüntüler.
        var item = await Query()
            .Where(x => x.Id == id &&
                (x.RequestedByUserId == userId ||
                 (x.SubmittedAt != null && x.ResponsibleUnitId == unitId)))
            .Select(x => new PortalRequestDetails
            {
                OwnerId = x.RequestedByUserId,
                UnitId = x.ResponsibleUnitId,
                SubTypeId = x.WorkSubTypeId,
                Description = x.Description,
                RequesterName = x.RequestedByUser.FirstName + " " + x.RequestedByUser.LastName,
                AssetName = x.Asset == null ? null : x.Asset.Name,
                LocationName = x.SiteLocation == null ? null : x.SiteLocation.Name,
                Item = new PortalRequestRow
                {
                    Id = x.Id,
                    Number = x.RequestNumber,
                    Title = x.Title,
                    UnitName = x.ResponsibleUnit.Name,
                    SubTypeName = x.WorkSubType.Name,
                    TypeName = x.WorkSubType.WorkType.Name,
                    IsSubmitted = x.SubmittedAt != null,
                    Status = x.Status.ToString(),
                    Date = x.RequestDate
                }
            })
            .SingleOrDefaultAsync(ct);
        if (item == null) return null;

        var geo = await _db.Set<WorkRequestGeoPoint>().AsNoTracking()
            .Where(x => x.WorkRequestId == id)
            .Select(x => new { x.Latitude, x.Longitude, x.Description })
            .SingleOrDefaultAsync(ct);
        if (geo != null)
        {
            item.Latitude = geo.Latitude;
            item.Longitude = geo.Longitude;
            item.LocationDescription = geo.Description;
            item.LocationName = string.IsNullOrWhiteSpace(geo.Description) ? "Haritadan seçilen konum" : geo.Description;
        }
        item.Timeline.Add(new PortalEventRow
        {
            Label = "Talep oluşturuldu",
            Description = "Sistem kaydı",
            Date = item.Item.Date
        });
        return item;
    }

    private IQueryable<WorkRequest> Query() => _db.WorkRequests.AsNoTracking();
}
