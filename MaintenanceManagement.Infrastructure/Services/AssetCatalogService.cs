using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.AssetCatalog;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services
{
    public sealed class AssetCatalogService : IAssetCatalogService
    {
        private readonly ApplicationDbContext _db;
        public AssetCatalogService(ApplicationDbContext db) => _db = db;

        private static string? Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var text = value.Trim();
            return text.Length > 100 ? text.Substring(0, 100) : text;
        }

        public async Task<AssetListPageVm> GetListAsync(AssetListFilter filter, CancellationToken ct = default)
        {
            filter ??= new AssetListFilter();
            var normalized = new AssetListFilter
            {
                Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim(),
                Code = Clean(filter.Code),
                AssetName = Clean(filter.AssetName),
                Status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim(),
                CategoryId = filter.CategoryId > 0 ? filter.CategoryId : null,
                Kind = Clean(filter.Kind),
                BrandModel = Clean(filter.BrandModel),
                Brand = Clean(filter.Brand),
                Model = Clean(filter.Model),
                ResponsibleUnit = Clean(filter.ResponsibleUnit),
                UsingUnit = Clean(filter.UsingUnit),
                Custodian = Clean(filter.Custodian),
                Barcode = Clean(filter.Barcode),
                CreatedFrom = filter.CreatedFrom,
                CreatedTo = filter.CreatedTo,
                Page = Math.Max(1, filter.Page),
                PageSize = new[] { 10, 20, 50, 100 }.Contains(filter.PageSize) ? filter.PageSize : 20
            };
            if (normalized.Search?.Length > 100) normalized.Search = normalized.Search.Substring(0, 100);

            var query = _db.Assets.AsNoTracking().AsQueryable();
            if (normalized.Search is { Length: > 0 } term)
            {
                query = query.Where(x =>
                    x.AssetCode.Contains(term) ||
                    x.Name.Contains(term) ||
                    (x.BarcodeNumber != null && x.BarcodeNumber.Contains(term)) ||
                    (x.SerialNumber != null && x.SerialNumber.Contains(term)) ||
                    (x.InventoryNumber != null && x.InventoryNumber.Contains(term)));
            }
            // V63: independent code and name filters; original Search remains compatible.
            if (!string.IsNullOrWhiteSpace(normalized.Code))
                query = query.Where(x => x.AssetCode.Contains(normalized.Code));
            if (!string.IsNullOrWhiteSpace(normalized.AssetName))
                query = query.Where(x => x.Name.Contains(normalized.AssetName));
            if (normalized.CategoryId.HasValue)
                query = query.Where(x => x.AssetKind.AssetCategoryId == normalized.CategoryId.Value);

            if (normalized.Status is { Length: > 0 } rawStatus)
            {
                if (Enum.TryParse<AssetStatusEnum>(rawStatus, true, out var status) &&
                    Enum.IsDefined(typeof(AssetStatusEnum), status))
                    query = query.Where(x => x.Status == status);
                else normalized.Status = null;
            }

            // V62: Each column filter is evaluated by SQL before Count/Skip/Take.
            if (!string.IsNullOrWhiteSpace(normalized.Kind))
                query = query.Where(x => x.AssetKind.Name.Contains(normalized.Kind));
            if (!string.IsNullOrWhiteSpace(normalized.BrandModel))
                query = query.Where(x => x.AssetModel.Name.Contains(normalized.BrandModel) ||
                    x.AssetModel.Brand.Name.Contains(normalized.BrandModel));
            // V64: Independent brand/model filters, combined with existing BrandModel when supplied.
            if (!string.IsNullOrWhiteSpace(normalized.Brand))
                query = query.Where(x => x.AssetModel.Brand.Name.Contains(normalized.Brand));
            if (!string.IsNullOrWhiteSpace(normalized.Model))
                query = query.Where(x => x.AssetModel.Name.Contains(normalized.Model));
            if (!string.IsNullOrWhiteSpace(normalized.ResponsibleUnit))
                query = query.Where(x => x.Unit.Name.Contains(normalized.ResponsibleUnit));
            if (!string.IsNullOrWhiteSpace(normalized.UsingUnit))
                query = query.Where(x => x.UsingUnit != null && x.UsingUnit.Name.Contains(normalized.UsingUnit));
            // Picker: personel filtresi yalnızca halen geçerli, iade edilmemiş zimmetleri tarar.
            var nowUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(normalized.Custodian))
            {
                var personName = normalized.Custodian;
                query = query.Where(x => x.AssetUsers.Any(au =>
                    au.EndDate == null && au.StartDate <= nowUtc &&
                    (au.User.FirstName.Contains(personName) ||
                     au.User.LastName.Contains(personName) ||
                     (au.User.FirstName + " " + au.User.LastName).Contains(personName))));
            }
            if (!string.IsNullOrWhiteSpace(normalized.Barcode))
                query = query.Where(x => x.BarcodeNumber != null && x.BarcodeNumber.Contains(normalized.Barcode));
            if (normalized.CreatedFrom.HasValue)
            {
                var lowerBound = normalized.CreatedFrom.Value.Date;
                query = query.Where(x => x.CreatedAt >= lowerBound);
            }
            if (normalized.CreatedTo.HasValue)
            {
                // Exclusive upper bound to include the entire selected date.
                var upperBound = normalized.CreatedTo.Value.Date.AddDays(1);
                query = query.Where(x => x.CreatedAt < upperBound);
            }

            var total = await query.CountAsync(ct);
            var pages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)normalized.PageSize);
            if (pages > 0) normalized.Page = Math.Min(normalized.Page, pages);
            else normalized.Page = 1;

            // Veritabanı seviyesinde projection + Skip/Take: tüm liste belleğe alınmaz.
            var records = await query
                .OrderByDescending(x => x.Id)
                .Skip((normalized.Page - 1) * normalized.PageSize)
                .Take(normalized.PageSize)
                .Select(x => new
                {
                    x.Id, x.AssetCode, x.Name, x.BarcodeNumber, x.Status, x.CreatedAt,
                    Category = x.AssetKind.AssetCategory.Name,
                    Kind = x.AssetKind.Name,
                    Brand = x.AssetModel.Brand.Name,
                    Model = x.AssetModel.Name,
                    ResponsibleUnit = x.Unit.Name,
                    UsingUnit = x.UsingUnit != null ? x.UsingUnit.Name : null,
                    // Select only one active assignment; never show returned/future zimmet.
                    CustodianName = x.AssetUsers
                        .Where(au => au.EndDate == null && au.StartDate <= nowUtc)
                        .OrderByDescending(au => au.StartDate)
                        .Select(au => au.User.FirstName + " " + au.User.LastName)
                        .FirstOrDefault()
                })
                .ToListAsync(ct);

            var categories = await _db.AssetCategories.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new AssetCategoryFilterVm { Id = x.Id, Name = x.Name })
                .ToListAsync(ct);

            return new AssetListPageVm
            {
                Filter = normalized,
                TotalCount = total,
                Categories = categories,
                Items = records.Select(x => new AssetListRowVm
                {
                    Id = x.Id, Code = x.AssetCode, Name = x.Name,
                    Category = x.Category, Kind = x.Kind, Brand = x.Brand,
                    Model = x.Model, ResponsibleUnit = x.ResponsibleUnit,
                    UsingUnit = x.UsingUnit, CustodianName = x.CustodianName,
                    Barcode = x.BarcodeNumber,
                    Status = x.Status.ToString(), CreatedAt = x.CreatedAt
                }).ToList()
            };
        }
    }
}
