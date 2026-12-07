using MaintenanceManagement.Application.DTOs.WarehouseOperations;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Application.Interfaces.Repositories;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.Infrastructure.Services
{
    /// <summary>
    /// Stok bakiyelerini ve hareket geçmişini transaction içerisinde yönetir.
    /// Ambar listesi bütün aktif ambarları gösterir; stok işlemi yetkisi ayrıca kontrol edilir.
    /// </summary>
    public sealed class WarehouseOperationsService : IWarehouseOperationsService
    {
        private readonly ApplicationDbContext _db;
        private readonly IMaterialCategoryUnitRepository _categoryUnits;
        private readonly IHostEnvironment _host;
        private readonly IConfiguration _configuration;
        private bool AssumeAdmin => WorkOrderTestMode.AssumeAdmin(_host,_configuration);

        public WarehouseOperationsService(ApplicationDbContext db, IMaterialCategoryUnitRepository categoryUnits,
            IHostEnvironment host, IConfiguration configuration)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _categoryUnits = categoryUnits ?? throw new ArgumentNullException(nameof(categoryUnits));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        }

        #region Helpers

        private async Task RequirePermissionAsync(
            int warehouseId,
            int userId,
            CancellationToken ct)
        {
            if (userId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Oturum kullanıcı kimliği bulunamadı. Giriş işlemindeki NameIdentifier claim'ini kontrol edin.");
            }

            if (warehouseId <= 0)
            {
                throw new ValidationException("Geçerli bir ambar seçiniz.");
            }

            var warehouse = await _db.Warehouses
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == warehouseId, ct);

            if (warehouse == null || !warehouse.IsActive)
            {
                throw new ValidationException("Ambar bulunamadı veya pasif durumdadır.");
            }

            // Development: depo personel ataması yapılmadığı için yalnızca TEST modunda
            // aktif sistem kullanıcısını yönetici kabul et. Stok, kategori ve miktar
            // doğrulamaları aynı kalır; Production'da bu dal çalışmaz.
            if (AssumeAdmin)
            {
                if (!await _db.Users.AsNoTracking().AnyAsync(x=>x.Id==userId && x.IsActive && x.HasSystemAccess,ct))
                    throw new UnauthorizedAccessException("Aktif sistem kullanıcısı bulunamadı.");
                return;
            }

            bool permitted = await _db.WarehousePersonnels
                .AsNoTracking()
                .AnyAsync(x =>
                    x.WarehouseId == warehouseId &&
                    x.UserId == userId &&
                    x.User.IsActive, ct);

            if (!permitted)
            {
                throw new UnauthorizedAccessException(
                    "Seçilen ambarda stok işlemi yapma yetkiniz bulunmuyor. " +
                    "Ambar Tanıtımı ekranından görevli personel atamasını kontrol ediniz.");
            }
        }

        // V38: Arayüz ve servis katmanında gerçek ambar görevlendirmesi zorunlu.
        // Geçici WorkOrderTestMode bu işleme erişim kapsamını genişletmez.
        private async Task RequireAssignedWarehouseAsync(int warehouseId, int userId, CancellationToken ct)
        {
            if (userId <= 0 || warehouseId <= 0)
                throw new UnauthorizedAccessException("Geçerli kullanıcı ve ambar gereklidir.");
            bool assigned = await _db.WarehousePersonnels.AsNoTracking().AnyAsync(p =>
                p.WarehouseId == warehouseId && p.Warehouse.IsActive &&
                p.UserId == userId && p.User.IsActive && p.User.HasSystemAccess, ct);
            if (!assigned)
                throw new UnauthorizedAccessException(
                    "Bu ambara atanmış değilsiniz. Ambar Tanıtımı > Görevli Personeller bölümünü kontrol ediniz.");
        }

        private static void CheckQuantity(decimal quantity)
        {
            if (quantity <= 0 || quantity > 999999999m)
            {
                throw new ValidationException(
                    "Miktar sıfırdan büyük ve 999999999 değerinden küçük veya eşit olmalıdır.");
            }
        }

        private async Task EnsureMaterialAsync(int materialId, CancellationToken ct)
        {
            if (materialId <= 0 ||
                !await _db.Materials.AnyAsync(x => x.Id == materialId && x.IsActive, ct))
            {
                throw new ValidationException("Aktif malzeme bulunamadı.");
            }
        }

        // Organizasyon kapsamı: seçilmiş birim, üst ve alt ilişkileriyle değerlendirilir.
        // Daire başkanlığına bağlı ambar, kategoriye seçilmiş herhangi bir alt
        // müdürlük/şeflik üzerinden uygun olabilir. Başka dairenin alt birimleri
        // yalnızca aynı ortak üstte olmak nedeniyle kabul edilmez.
        private async Task<bool> CategoryAllowsWarehouseAsync(
            int materialCategoryId, int? warehouseUnitId, CancellationToken ct)
        {
            var selectedUnitIds = await _categoryUnits.GetUnitIdsByCategoryIdAsync(
                materialCategoryId, ct);

            // Kategori için kapsam seçilmemişse bütün ambarlara açıktır.
            if (selectedUnitIds.Count == 0) return true;
            if (!warehouseUnitId.HasValue) return false;

            var units = await _db.Units.AsNoTracking()
                .Select(x => new { x.Id, x.ParentUnitId })
                .ToListAsync(ct);
            var parents = units.ToDictionary(x => x.Id, x => x.ParentUnitId);
            var selected = selectedUnitIds.ToHashSet();
            int warehouseUnit = warehouseUnitId.Value;

            // 1. Kategoride seçilen birim ambarın kendi birimi veya üstü mü?
            if (IsSameOrDescendant(warehouseUnit, selected, parents))
                return true;

            // 2. Kategoride seçilen alt müdürlük/şeflik, ambarın bağlı olduğu
            //    Daire Başkanlığı ya da Genel Müdürlük altında mı?
            foreach (int selectedUnitId in selected)
            {
                if (IsSameOrDescendant(
                    selectedUnitId,
                    new HashSet<int> { warehouseUnit },
                    parents))
                    return true;
            }

            return false;
        }

        private static bool IsSameOrDescendant(
            int unitId,
            HashSet<int> allowedAncestors,
            Dictionary<int, int?> parents)
        {
            var visited = new HashSet<int>();
            int? current = unitId;
            while (current.HasValue && visited.Add(current.Value))
            {
                if (allowedAncestors.Contains(current.Value)) return true;
                if (!parents.TryGetValue(current.Value, out int? parent)) break;
                current = parent;
            }
            return false;
        }

        private async Task EnsureCategoryAllowedAsync(
            int warehouseId, int materialId, CancellationToken ct)
        {
            var warehouse = await _db.Warehouses.AsNoTracking()
                .Where(x => x.Id == warehouseId && x.IsActive)
                .Select(x => new { x.UnitId }).SingleOrDefaultAsync(ct);
            if (warehouse == null) throw new ValidationException("Ambar bulunamadı veya pasif.");
            var material = await _db.Materials.AsNoTracking()
                .Where(x => x.Id == materialId && x.IsActive)
                .Select(x => new { x.MaterialCategoryId })
                .SingleOrDefaultAsync(ct);
            if (material == null) throw new ValidationException("Aktif malzeme bulunamadı.");
            int? categoryId = material.MaterialCategoryId;
            if (!categoryId.HasValue || categoryId.Value <= 0)
                throw new ValidationException("Malzeme kategoriye bağlanmadan stok işlemi yapılamaz.");
            if (!await CategoryAllowsWarehouseAsync(
                    categoryId.Value, warehouse.UnitId, ct))
                throw new ValidationException(
                    "Malzemenin kategorisi seçilen ambarın organizasyon kapsamına uygun değil.");
        }

        private async Task RequireActiveWarehouseAsync(int warehouseId, CancellationToken ct)
        {
            if (!await _db.Warehouses.AsNoTracking()
                .AnyAsync(x => x.Id == warehouseId && x.IsActive, ct))
                throw new ValidationException("Hedef ambar bulunamadı veya pasif.");
        }

        private static string NewReference(string prefix)
        {
            return prefix + "-" + Guid.NewGuid()
                .ToString("N")
                .Substring(0, 20)
                .ToUpperInvariant();
        }

        private void AddMovement(
            int warehouseId,
            int materialId,
            int userId,
            decimal quantity,
            StockMovementTypeEnum type,
            string reference,
            string? description)
        {
            var now = DateTime.UtcNow;

            _db.StockMovements.Add(new StockMovement
            {
                WarehouseId = warehouseId,
                MaterialId = materialId,
                PerformedByUserId = userId,
                Quantity = quantity,
                MovementType = type,
                ReferenceNumber = reference,
                Description = string.IsNullOrWhiteSpace(description)
                    ? null
                    : description.Trim(),
                MovementDate = now,
                CreatedAt = now
            });
        }

        private async Task ChangeStockAsync(
            int warehouseId,
            int materialId,
            decimal delta,
            CancellationToken ct)
        {
            var stock = await _db.WarehouseStocks
                .SingleOrDefaultAsync(x =>
                    x.WarehouseId == warehouseId &&
                    x.MaterialId == materialId, ct);

            if (stock == null)
            {
                if (delta < 0)
                {
                    throw new ValidationException(
                        "Seçilen ambarda bu malzemeye ait stok kaydı bulunmuyor.");
                }

                stock = new WarehouseStock
                {
                    WarehouseId = warehouseId,
                    MaterialId = materialId,
                    Quantity = delta,
                    CreatedAt = DateTime.UtcNow
                };

                _db.WarehouseStocks.Add(stock);
                return;
            }

            // V31: Stok çıkışı ve transferler, başka iş emirlerine ayrılmış
            // miktarı kullanamaz. İptal/tamamlanan işler rezervasyon tutmaz.
            var reserved = await _db.WorkOrderMaterialReservations.AsNoTracking()
                .Where(r => r.IsActive && r.WarehouseId == warehouseId &&
                    r.MaterialId == materialId && r.WorkOrder.Status != WorkStatusEnum.Cancelled &&
                    r.WorkOrder.Status != WorkStatusEnum.Completed)
                .SumAsync(r => (decimal?)r.Quantity, ct) ?? 0m;
            if (stock.Quantity + delta < reserved)
                throw new ValidationException("Stok miktarı başka iş emirlerine ayrılmıştır. Kullanılabilir stok yetersiz.");

            stock.Quantity += delta;
            stock.UpdatedAt = DateTime.UtcNow;
        }

        #endregion

        #region Stock In

        public async Task<string> StockInAsync(
            StockOperationInput input,
            int userId,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            CheckQuantity(input.Quantity);

            await using var transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, ct);

            await RequirePermissionAsync(input.WarehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(input.WarehouseId, userId, ct);
            await EnsureMaterialAsync(input.MaterialId, ct);
            await EnsureCategoryAllowedAsync(input.WarehouseId, input.MaterialId, ct);

            string reference = NewReference("GIR");

            await ChangeStockAsync(
                input.WarehouseId, input.MaterialId, input.Quantity, ct);

            AddMovement(
                input.WarehouseId, input.MaterialId, userId,
                input.Quantity, StockMovementTypeEnum.In,
                reference, input.Description);

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return reference;
        }

        #endregion

        #region Stock Out

        // V38: Bağımsız stok çıkışı kapatılmıştır. İş emri kesin tüketimi
        // ConsumeForWorkOrderAsync üzerinden; transfer çıkışı TransferCartAsync üzerinden yürür.
        public Task<string> StockOutAsync(StockOperationInput input, int userId,
            CancellationToken ct = default)
            => throw new InvalidOperationException(
                "Doğrudan stok çıkışı kapalıdır. Malzeme tüketimi onaylanan iş emri üzerinden gerçekleştirilir.");

        #endregion

        #region Transfer

        public async Task<string> TransferAsync(
            WarehouseTransferInput input,
            int userId,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            CheckQuantity(input.Quantity);

            if (input.SourceWarehouseId == input.TargetWarehouseId)
            {
                throw new ValidationException(
                    "Kaynak ve hedef ambar farklı olmalıdır.");
            }

            await using var transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, ct);

            // Kaynakta atama aranır; hedefte bütün aktif ambarlar adaydır.
            await RequirePermissionAsync(input.SourceWarehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(input.SourceWarehouseId, userId, ct);
            await RequireActiveWarehouseAsync(input.TargetWarehouseId, ct);
            await EnsureMaterialAsync(input.MaterialId, ct);
            await EnsureCategoryAllowedAsync(input.SourceWarehouseId, input.MaterialId, ct);
            await EnsureCategoryAllowedAsync(input.TargetWarehouseId, input.MaterialId, ct);
            // Hem kaynak hem hedef kategori organizasyon kapsamına uygun olmalı.

            string reference = NewReference("TRF");

            await ChangeStockAsync(
                input.SourceWarehouseId, input.MaterialId, -input.Quantity, ct);
            await ChangeStockAsync(
                input.TargetWarehouseId, input.MaterialId, input.Quantity, ct);

            AddMovement(
                input.SourceWarehouseId, input.MaterialId, userId,
                input.Quantity, StockMovementTypeEnum.Out,
                reference, input.Description);

            AddMovement(
                input.TargetWarehouseId, input.MaterialId, userId,
                input.Quantity, StockMovementTypeEnum.In,
                reference, input.Description);

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return reference;
        }

        // Kaynak stokta bulunan ve hedef organizasyonda kullanılabilecek aktif malzemeler.
        public async Task<IReadOnlyList<TransferMaterialOption>> GetTransferableMaterialsAsync(
            int sourceWarehouseId, int targetWarehouseId, int userId, CancellationToken ct = default)
        {
            if (sourceWarehouseId == targetWarehouseId)
                throw new ValidationException("Kaynak ve hedef ambar farklı olmalıdır.");
            await RequirePermissionAsync(sourceWarehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(sourceWarehouseId, userId, ct);
            await RequireActiveWarehouseAsync(targetWarehouseId, ct);

            var source = await _db.Warehouses.AsNoTracking()
                .Where(x => x.Id == sourceWarehouseId)
                .Select(x => new { x.UnitId }).SingleAsync(ct);
            var target = await _db.Warehouses.AsNoTracking()
                .Where(x => x.Id == targetWarehouseId)
                .Select(x => new { x.UnitId }).SingleAsync(ct);
            var stock = await _db.WarehouseStocks.AsNoTracking()
                .Where(x => x.WarehouseId == sourceWarehouseId && x.Quantity > 0 && x.Material.IsActive)
                .Select(x => new {
                    x.MaterialId, x.Quantity, x.Material.MaterialCategoryId,
                    x.Material.MaterialCode, x.Material.Name,
                    Unit = x.Material.MeasurementUnit.Symbol
                }).OrderBy(x => x.Name).ToListAsync(ct);
            var result = new List<TransferMaterialOption>();
            var sourceAllowed = new Dictionary<int, bool>();
            var targetAllowed = new Dictionary<int, bool>();
            foreach (var item in stock)
            {
                int? categoryId = item.MaterialCategoryId;
                if (!categoryId.HasValue || categoryId.Value <= 0) continue;
                int cat = categoryId.Value;
                if (!sourceAllowed.TryGetValue(cat, out var allowedSource))
                {
                    allowedSource = await CategoryAllowsWarehouseAsync(cat, source.UnitId, ct);
                    sourceAllowed[cat] = allowedSource;
                }
                if (!targetAllowed.TryGetValue(cat, out var allowedTarget))
                {
                    allowedTarget = await CategoryAllowsWarehouseAsync(cat, target.UnitId, ct);
                    targetAllowed[cat] = allowedTarget;
                }
                if (allowedSource && allowedTarget)
                    result.Add(new TransferMaterialOption {
                        Id = item.MaterialId,
                        Text = item.MaterialCode + " - " + item.Name,
                        AvailableQuantity = item.Quantity,
                        Unit = item.Unit
                    });
            }
            return result;
        }

        // Sepetteki bütün kalemler tek Serializable transaction içinde transfer edilir.
        public async Task<string> TransferCartAsync(
            WarehouseTransferCartInput input, int userId, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            if (input.SourceWarehouseId <= 0 || input.TargetWarehouseId <= 0 ||
                input.SourceWarehouseId == input.TargetWarehouseId)
                throw new ValidationException("Farklı ve geçerli iki ambar seçiniz.");
            if (input.Items == null || input.Items.Count == 0 || input.Items.Count > 100)
                throw new ValidationException("Sepette 1 ile 100 arasında malzeme bulunmalıdır.");
            if (input.Items.Any(x => x.MaterialId <= 0) ||
                input.Items.Select(x => x.MaterialId).Distinct().Count() != input.Items.Count)
                throw new ValidationException("Aynı malzeme sepette bir kez bulunabilir.");
            foreach (var item in input.Items) CheckQuantity(item.Quantity);

            await using var transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await RequirePermissionAsync(input.SourceWarehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(input.SourceWarehouseId, userId, ct);
            await RequireActiveWarehouseAsync(input.TargetWarehouseId, ct);
            string reference = NewReference("TRF");
            foreach (var item in input.Items)
            {
                await EnsureMaterialAsync(item.MaterialId, ct);
                await EnsureCategoryAllowedAsync(input.SourceWarehouseId, item.MaterialId, ct);
                await EnsureCategoryAllowedAsync(input.TargetWarehouseId, item.MaterialId, ct);
                await ChangeStockAsync(input.SourceWarehouseId, item.MaterialId, -item.Quantity, ct);
                await ChangeStockAsync(input.TargetWarehouseId, item.MaterialId, item.Quantity, ct);
                AddMovement(input.SourceWarehouseId, item.MaterialId, userId,
                    item.Quantity, StockMovementTypeEnum.Out, reference, input.Description);
                AddMovement(input.TargetWarehouseId, item.MaterialId, userId,
                    item.Quantity, StockMovementTypeEnum.In, reference, input.Description);
            }
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return reference;
        }

        // İş emrinde fiilen kullanılan malzeme: stok düşümü, hareket ve
        // WorkOrderMaterial ilişkilendirmesi tek transaction içinde yapılır.
        // İş emri ekranındaki "Malzeme Kullan" butonu bu metodu çağırmalıdır.
        public async Task<string> ConsumeForWorkOrderAsync(
            WorkOrderMaterialUsageInput input, int userId,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            CheckQuantity(input.Quantity);
            if (input.WorkOrderId <= 0 ||
                !await _db.WorkOrders.AsNoTracking()
                    .AnyAsync(x => x.Id == input.WorkOrderId, ct))
                throw new ValidationException("Geçerli bir iş emri bulunamadı.");

            // V31: Şef onayı sırasında dış transaction zaten açıktır.
            // İkinci bir transaction başlatma; hareket aynı onay transaction'ında kalsın.
            var ownsTransaction = _db.Database.CurrentTransaction == null;
            await using var transaction = ownsTransaction
                ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
                : null;
            await RequirePermissionAsync(input.WarehouseId, userId, ct);
            await EnsureMaterialAsync(input.MaterialId, ct);
            await EnsureCategoryAllowedAsync(input.WarehouseId, input.MaterialId, ct);
            await ChangeStockAsync(input.WarehouseId, input.MaterialId, -input.Quantity, ct);

            string reference = NewReference("ISE");
            var now = DateTime.UtcNow;
            var movement = new StockMovement
            {
                WarehouseId = input.WarehouseId,
                MaterialId = input.MaterialId,
                PerformedByUserId = userId,
                Quantity = input.Quantity,
                MovementType = StockMovementTypeEnum.Out,
                ReferenceNumber = reference,
                Description = "İş emri #" + input.WorkOrderId + " - " + (input.Description ?? "Malzeme kullanımı"),
                MovementDate = now,
                CreatedAt = now
            };
            _db.StockMovements.Add(movement);
            _db.WorkOrderMaterials.Add(new WorkOrderMaterial
            {
                WorkOrderId = input.WorkOrderId,
                WarehouseId = input.WarehouseId,
                MaterialId = input.MaterialId,
                Quantity = input.Quantity,
                StockMovement = movement,
                CreatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            if (ownsTransaction && transaction != null)
                await transaction.CommitAsync(ct);
            return reference;
        }

        #endregion

        #region Warehouse Options

        // Mevcut interface ile uyumlu: tüm aktif ambarlar, organizasyon yoluyla.
        public async Task<IReadOnlyList<OptionRow>> GetWarehousesAsync(
            int userId, CancellationToken ct = default)
            => await BuildWarehouseOptionsAsync(false, userId, ct);

        // Stok giriş/çıkış ve transfer kaynağı için yalnızca görevlendirilenler.
        public async Task<IReadOnlyList<OptionRow>> GetAuthorizedWarehousesAsync(
            int userId, CancellationToken ct = default)
            => await BuildWarehouseOptionsAsync(true, userId, ct);

        private async Task<IReadOnlyList<OptionRow>> BuildWarehouseOptionsAsync(
            bool onlyAuthorized, int userId, CancellationToken ct)
        {
            if (userId <= 0) throw new UnauthorizedAccessException("Oturum kullanıcı kimliği bulunamadı.");
            var units = await _db.Units.AsNoTracking()
                .Select(x => new { x.Id, x.Name, x.ParentUnitId })
                .ToListAsync(ct);
            var byId = units.ToDictionary(x => x.Id);
            var query = _db.Warehouses.AsNoTracking().Where(x => x.IsActive);
            if (onlyAuthorized)
                query = query.Where(w => _db.WarehousePersonnels.Any(p =>
                    p.WarehouseId == w.Id && p.UserId == userId && p.User.IsActive && p.User.HasSystemAccess));
            var warehouses = await query.Select(x => new { x.Id, x.Name, x.Code, x.UnitId })
                .ToListAsync(ct);
            var list = new List<OptionRow>();
            foreach (var w in warehouses)
            {
                var parts = new List<string>();
                var visited = new HashSet<int>();
                int? current = w.UnitId;
                while (current.HasValue && visited.Add(current.Value)
                       && byId.TryGetValue(current.Value, out var u))
                {
                    parts.Add(u.Name);
                    current = u.ParentUnitId;
                }
                parts.Reverse();
                string path = parts.Count == 0 ? "Ortak Ambar" : string.Join(" › ", parts);
                list.Add(new OptionRow
                {
                    Id = w.Id, UnitId = w.UnitId,
                    OrganizationPath = path,
                    Depth = Math.Max(0, parts.Count - 1),
                    Text = w.Code + " - " + w.Name
                });
            }
            return list.OrderBy(x => x.OrganizationPath).ThenBy(x => x.Text).ToList();
        }

        // Ambarın organizasyonunda kullanılabilen aktif malzemeleri getirir.
        public async Task<IReadOnlyList<OptionRow>> GetMaterialsForWarehouseAsync(
            int warehouseId, int userId, bool onlyStocked = false,
            CancellationToken ct = default)
        {
            await RequirePermissionAsync(warehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(warehouseId, userId, ct);
            var warehouse = await _db.Warehouses.AsNoTracking()
                .Where(x => x.Id == warehouseId)
                .Select(x => new { x.UnitId }).SingleAsync(ct);
            var materialQuery = _db.Materials.AsNoTracking().Where(x => x.IsActive);
            if (onlyStocked)
                materialQuery = materialQuery.Where(x => _db.WarehouseStocks.Any(s =>
                    s.MaterialId == x.Id && s.WarehouseId == warehouseId && s.Quantity > 0));
            var materials = await materialQuery
                .Select(x => new { x.Id, x.Name, x.MaterialCode, x.MaterialCategoryId })
                .OrderBy(x => x.Name).ToListAsync(ct);
            var result = new List<OptionRow>();
            var allowedByCategory = new Dictionary<int, bool>();
            foreach (var m in materials)
            {
                int? categoryId = m.MaterialCategoryId;
                if (!categoryId.HasValue || categoryId.Value <= 0) continue;
                if (!allowedByCategory.TryGetValue(categoryId.Value, out bool allowed))
                {
                    allowed = await CategoryAllowsWarehouseAsync(
                        categoryId.Value, warehouse.UnitId, ct);
                    allowedByCategory[categoryId.Value] = allowed;
                }
                if (allowed) result.Add(new OptionRow
                {
                    Id = m.Id, Text = m.MaterialCode + " - " + m.Name
                });
            }
            return result;
        }

        // Hedef için ne personel ataması ne kategori kapsamı aranır.
        // Kaynak ambar yetkisi ve kaynak malzeme organizasyon kapsamı korunur.
        public async Task<IReadOnlyList<OptionRow>> GetTransferTargetsAsync(
            int sourceWarehouseId, int materialId, int userId,
            CancellationToken ct = default)
        {
            await RequirePermissionAsync(sourceWarehouseId, userId, ct);
            await RequireAssignedWarehouseAsync(sourceWarehouseId, userId, ct);
            await EnsureMaterialAsync(materialId, ct);
            await EnsureCategoryAllowedAsync(sourceWarehouseId, materialId, ct);

            // Hedef birimle kategori kapsamı uyumlu olan aktif ambarlar.
            var all = await GetWarehousesAsync(userId, ct);
            var categoryId = await _db.Materials.AsNoTracking()
                .Where(x => x.Id == materialId)
                .Select(x => (int?)x.MaterialCategoryId).SingleAsync(ct);
            if (!categoryId.HasValue || categoryId.Value <= 0) return Array.Empty<OptionRow>();
            var results = new List<OptionRow>();
            foreach (var w in all.Where(x => x.Id != sourceWarehouseId))
            {
                if (await CategoryAllowsWarehouseAsync(categoryId.Value, w.UnitId, ct)) results.Add(w);
            }
            return results;
        }

        #endregion

        #region Material Options

        public async Task<IReadOnlyList<OptionRow>> GetMaterialsAsync(
            CancellationToken ct = default)
        {
            return await _db.Materials
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new OptionRow
                {
                    Id = x.Id,
                    Text = x.MaterialCode + " - " + x.Name
                })
                .ToListAsync(ct);
        }

        #endregion

        #region Movement History

        public async Task<MovementHistoryResult> GetMovementHistoryAsync(
            int userId, MovementHistoryFilter filter, CancellationToken ct = default)
        {
            if (userId <= 0) throw new UnauthorizedAccessException("Oturum kullanıcı kimliği bulunamadı.");
            filter ??= new MovementHistoryFilter();
            int pageSize = filter.PageSize is 10 or 20 or 50 ? filter.PageSize : 20;
            int page = Math.Max(1, filter.Page);
            if (filter.DateFrom.HasValue && filter.DateTo.HasValue && filter.DateFrom > filter.DateTo)
                throw new ValidationException("Başlangıç tarihi bitiş tarihinden sonra olamaz.");

            // Yetkilendirme SQL tarafında uygulanır; istemci WarehouseId göndermiş olsa da kapsam açılamaz.
            var query = _db.StockMovements.AsNoTracking().Where(x =>
                x.Warehouse.WarehousePersonnels.Any(p => p.UserId == userId &&
                    p.User.IsActive && p.User.HasSystemAccess));
            if (filter.WarehouseId.HasValue)
                query = query.Where(x => x.WarehouseId == filter.WarehouseId.Value);
            if (filter.DateFrom.HasValue)
                query = query.Where(x => x.MovementDate >= filter.DateFrom.Value.Date);
            if (filter.DateTo.HasValue)
            {
                var before = filter.DateTo.Value.Date.AddDays(1);
                query = query.Where(x => x.MovementDate < before);
            }
            switch (filter.Operation?.Trim().ToLowerInvariant())
            {
                case "stockin":
                    query = query.Where(x => x.MovementType == StockMovementTypeEnum.In &&
                        !x.ReferenceNumber.StartsWith("TRF-")); break;
                case "transferin":
                    query = query.Where(x => x.MovementType == StockMovementTypeEnum.In &&
                        x.ReferenceNumber.StartsWith("TRF-")); break;
                case "transferout":
                    query = query.Where(x => x.MovementType == StockMovementTypeEnum.Out &&
                        x.ReferenceNumber.StartsWith("TRF-")); break;
                case "workorder":
                    query = query.Where(x => x.ReferenceNumber.StartsWith("ISE-")); break;
            }
            if (!string.IsNullOrWhiteSpace(filter.Target))
            {
                var term = filter.Target.Trim();
                // Ekrandaki "Hedef Ambar" sütunuyla aynı mantık:
                // transfer girişinde mevcut ambar hedef, transfer çıkışında karşı ambar hedef;
                // manuel stok girişinde de mevcut ambar hedeftir.
                query = query.Where(x =>
                    (x.MovementType == StockMovementTypeEnum.In && x.Warehouse.Name.Contains(term)) ||
                    (x.ReferenceNumber.StartsWith("TRF-") && x.MovementType == StockMovementTypeEnum.Out &&
                     _db.StockMovements.Any(p => p.ReferenceNumber == x.ReferenceNumber &&
                         p.Id != x.Id && p.MovementType == StockMovementTypeEnum.In &&
                         p.Warehouse.Name.Contains(term))));
            }
            if (!string.IsNullOrWhiteSpace(filter.Material))
            { var term = filter.Material.Trim(); query = query.Where(x => x.Material.Name.Contains(term)); }
            if (filter.Quantity.HasValue)
                query = query.Where(x => x.Quantity == filter.Quantity.Value);
            if (!string.IsNullOrWhiteSpace(filter.Reference))
            { var term = filter.Reference.Trim(); query = query.Where(x => x.ReferenceNumber.Contains(term)); }
            if (!string.IsNullOrWhiteSpace(filter.Personnel))
            { var term = filter.Personnel.Trim(); query = query.Where(x =>
                (x.PerformedByUser.FirstName + " " + x.PerformedByUser.LastName).Contains(term)); }
            if (!string.IsNullOrWhiteSpace(filter.Description))
            { var term = filter.Description.Trim(); query = query.Where(x =>
                x.Description != null && x.Description.Contains(term)); }

            int count = await query.CountAsync(ct);
            // Sayfa numarasını toplam sayfaya göre sınırla.
            page = Math.Min(page, Math.Max(1, (int)Math.Ceiling((double)count / pageSize)));
            var desc = filter.Desc;
            query = (filter.Sort?.ToLowerInvariant()) switch
            {
                "material" => desc ? query.OrderByDescending(x => x.Material.Name).ThenByDescending(x => x.Id)
                                   : query.OrderBy(x => x.Material.Name).ThenBy(x => x.Id),
                "quantity" => desc ? query.OrderByDescending(x => x.Quantity).ThenByDescending(x => x.Id)
                                   : query.OrderBy(x => x.Quantity).ThenBy(x => x.Id),
                "reference" => desc ? query.OrderByDescending(x => x.ReferenceNumber).ThenByDescending(x => x.Id)
                                    : query.OrderBy(x => x.ReferenceNumber).ThenBy(x => x.Id),
                "warehouse" => desc ? query.OrderByDescending(x => x.Warehouse.Name).ThenByDescending(x => x.Id)
                                    : query.OrderBy(x => x.Warehouse.Name).ThenBy(x => x.Id),
                _ => desc ? query.OrderByDescending(x => x.MovementDate).ThenByDescending(x => x.Id)
                          : query.OrderBy(x => x.MovementDate).ThenBy(x => x.Id)
            };
            var history = await query.Skip((page - 1) * pageSize).Take(pageSize)
                .Select(x => new MovementRow
                {
                    Id = x.Id, Date = x.MovementDate, Warehouse = x.Warehouse.Name,
                    Material = x.Material.Name, Unit = x.Material.MeasurementUnit.Symbol,
                    Reference = x.ReferenceNumber, Description = x.Description ?? "",
                    Direction = x.MovementType == StockMovementTypeEnum.In ? "Giriş" : "Çıkış",
                    Quantity = x.Quantity,
                    Personnel = x.PerformedByUser.FirstName + " " + x.PerformedByUser.LastName
                }).ToListAsync(ct);
            var refs = history.Where(x => x.Reference.StartsWith("TRF-"))
                .Select(x => x.Reference).Distinct().ToList();
            if (refs.Count > 0)
            {
                var pairs = await _db.StockMovements.AsNoTracking()
                    .Where(x => refs.Contains(x.ReferenceNumber))
                    .Select(x => new { x.Id, x.ReferenceNumber, x.MovementType, Warehouse = x.Warehouse.Name })
                    .ToListAsync(ct);
                foreach (var item in history.Where(x => x.Reference.StartsWith("TRF-")))
                {
                    var counterpart = pairs.FirstOrDefault(x =>
                        x.ReferenceNumber == item.Reference && x.Id != item.Id &&
                        x.MovementType != (item.Direction == "Giriş" ? StockMovementTypeEnum.In : StockMovementTypeEnum.Out));
                    if (counterpart == null) continue;
                    if (item.Direction == "Çıkış") item.TargetWarehouse = counterpart.Warehouse;
                    else item.SourceWarehouse = counterpart.Warehouse;
                }
            }
            return new MovementHistoryResult
            { Items = history, TotalCount = count, Page = page, PageSize = pageSize };
        }

        public async Task<IReadOnlyList<MovementRow>> GetMovementsAsync(
            int userId,
            int? warehouseId,
            string? search,
            CancellationToken ct = default)
        {
            if (userId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Oturum kullanıcı kimliği bulunamadı.");
            }

            var query = _db.StockMovements
                .AsNoTracking()
                .Where(x => x.Warehouse.WarehousePersonnels
                    .Any(p => p.UserId == userId));

            if (warehouseId.HasValue)
            {
                query = query.Where(x => x.WarehouseId == warehouseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                query = query.Where(x =>
                    x.ReferenceNumber.Contains(term) ||
                    x.Material.Name.Contains(term));
            }

            var history = await query
                .OrderByDescending(x => x.MovementDate)
                .ThenByDescending(x => x.Id)
                .Take(500)
                .Select(x => new MovementRow
                {
                    Id = x.Id,
                    Date = x.MovementDate,
                    Warehouse = x.Warehouse.Name,
                    Material = x.Material.Name,
                    Unit = x.Material.MeasurementUnit.Symbol,
                    Reference = x.ReferenceNumber,
                    Description = x.Description ?? "",
                    Direction = x.MovementType == StockMovementTypeEnum.In
                        ? "Giriş"
                        : "Çıkış",
                    Quantity = x.Quantity,
                    Personnel = x.PerformedByUser.FirstName + " " +
                                x.PerformedByUser.LastName
                })
                .ToListAsync(ct);

            // Her hareketin karşı ambarını ortak TRF referansından çöz.
            // Sayfalama dışında kalan karşı hareketleri de ayrıca getirir.
            var refs = history.Where(x => x.Reference.StartsWith("TRF-"))
                .Select(x => x.Reference).Distinct().ToList();
            if (refs.Count > 0)
            {
                var pairs = await _db.StockMovements.AsNoTracking()
                    .Where(x => refs.Contains(x.ReferenceNumber))
                    .Select(x => new
                    {
                        x.Id, x.ReferenceNumber, x.MovementType,
                        Warehouse = x.Warehouse.Name
                    }).ToListAsync(ct);

                foreach (var item in history.Where(x => x.Reference.StartsWith("TRF-")))
                {
                    item.Operation = "Transfer";
                    var counterpart = pairs.FirstOrDefault(x =>
                        x.ReferenceNumber == item.Reference && x.Id != item.Id &&
                        x.MovementType != (item.Direction == "Giriş"
                            ? StockMovementTypeEnum.In : StockMovementTypeEnum.Out));
                    if (counterpart != null)
                    {
                        if (item.Direction == "Çıkış") item.TargetWarehouse = counterpart.Warehouse;
                        else item.SourceWarehouse = counterpart.Warehouse;
                    }
                }
            }
            return history;
        }

        #endregion

        #region Warehouse Stocks

        // V42 - Stok havuzu: İş emrine ayrılan miktar, fiziksel stoktan ayrı hesaplanır.
        // Okuma kapsamı WarehousePersonnel ile sınırlandırılır (test modu bypass edemez).
        public async Task<StockAvailabilityResult> GetStockAvailabilityAsync(
            int userId, int warehouseId, string? search, int page=1, int pageSize=20,
            CancellationToken ct=default)
        {
            await RequireAssignedWarehouseAsync(warehouseId, userId, ct);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);
            var stocks = _db.WarehouseStocks.AsNoTracking()
                .Where(s => s.WarehouseId == warehouseId);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                stocks = stocks.Where(s => s.Material.Name.Contains(term));
            }
            var count = await stocks.CountAsync(ct);
            var rows = await stocks.OrderBy(s => s.Material.Name).ThenBy(s => s.MaterialId)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(s => new StockAvailabilityRow
                {
                    MaterialId = s.MaterialId,
                    Material = s.Material.Name,
                    Unit = s.Material.MeasurementUnit.Symbol,
                    CurrentQuantity = s.Quantity
                }).ToListAsync(ct);
            if (rows.Count != 0)
            {
                var ids = rows.Select(r => r.MaterialId).ToList();
                var reserved = await _db.WorkOrderMaterialReservations.AsNoTracking()
                    .Where(r => r.IsActive && r.WarehouseId == warehouseId &&
                        ids.Contains(r.MaterialId) &&
                        r.WorkOrder.Status != WorkStatusEnum.Cancelled &&
                        r.WorkOrder.Status != WorkStatusEnum.Completed)
                    .GroupBy(r => r.MaterialId)
                    .Select(g => new { MaterialId = g.Key, Quantity = g.Sum(r => r.Quantity) })
                    .ToDictionaryAsync(x => x.MaterialId, x => x.Quantity, ct);
                foreach (var row in rows)
                    row.AssignedToWorkOrderQuantity = reserved.GetValueOrDefault(row.MaterialId);
            }
            return new StockAvailabilityResult { Items=rows, TotalCount=count, Page=page, PageSize=pageSize };
        }

        public async Task<IReadOnlyList<StockRow>> GetStocksAsync(
            int userId,
            int? warehouseId,
            CancellationToken ct = default)
        {
            if (userId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Oturum kullanıcı kimliği bulunamadı.");
            }

            var query = _db.WarehouseStocks
                .AsNoTracking()
                .Where(x => x.Warehouse.WarehousePersonnels
                    .Any(p => p.UserId == userId));

            if (warehouseId.HasValue)
            {
                query = query.Where(x => x.WarehouseId == warehouseId.Value);
            }

            return await query
                .OrderBy(x => x.Warehouse.Name)
                .ThenBy(x => x.Material.Name)
                .Select(x => new StockRow
                {
                    WarehouseId = x.WarehouseId,
                    Warehouse = x.Warehouse.Name,
                    Material = x.Material.Name,
                    Unit = x.Material.MeasurementUnit.Symbol,
                    Quantity = x.Quantity,
                    Minimum = x.Material.MinimumStockLevel
                })
                .ToListAsync(ct);
        }

        #endregion

        #region Work Order Uses

        // Mevcut arayüz sözleşmesi diğer çağıranlar için korunmuştur.
        public Task<IReadOnlyList<WorkOrderUseRow>> GetWorkOrderUsesAsync(
            int userId, string? search, CancellationToken ct = default)
            => GetWorkOrderUsesInternalAsync(userId, null, search, ct);

        public Task<IReadOnlyList<WorkOrderUseRow>> GetWorkOrderUsesForWarehouseAsync(
            int userId, int warehouseId, string? search, CancellationToken ct = default)
        {
            if (warehouseId <= 0) throw new ValidationException("Lütfen bir ambar seçiniz.");
            return GetWorkOrderUsesInternalAsync(userId, warehouseId, search, ct);
        }

        private async Task<IReadOnlyList<WorkOrderUseRow>> GetWorkOrderUsesInternalAsync(
            int userId, int? warehouseId, string? search, CancellationToken ct)
        {
            if (userId <= 0)
                throw new UnauthorizedAccessException("Oturum kullanıcı kimliği bulunamadı.");

            // Ayrılmış malzemeler stok hareketi değildir; kesin tüketimlerle aynı ekranda
            // fakat farklı durum etiketiyle gösterilir.
            var finalized = _db.WorkOrderMaterials.AsNoTracking().Where(x =>
                x.Warehouse.WarehousePersonnels.Any(p => p.UserId == userId && p.User.IsActive));
            var reserved = _db.WorkOrderMaterialReservations.AsNoTracking().Where(x =>
                x.IsActive && x.Warehouse.WarehousePersonnels.Any(p =>
                    p.UserId == userId && p.User.IsActive));
            if (warehouseId.HasValue)
            {
                // Hem rezerve hem tüketilmiş kayıtlar aynı yetkili ambarla sınırlandırılır.
                finalized = finalized.Where(x => x.WarehouseId == warehouseId.Value);
                reserved = reserved.Where(x => x.WarehouseId == warehouseId.Value);
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                finalized = finalized.Where(x => x.WorkOrder.WorkOrderNumber.Contains(term) ||
                    x.Material.Name.Contains(term));
                reserved = reserved.Where(x => x.WorkOrder.WorkOrderNumber.Contains(term) ||
                    x.Material.Name.Contains(term));
            }
            var usedRows = await finalized.OrderByDescending(x => x.CreatedAt).Take(500)
                .Select(x => new WorkOrderUseRow
                {
                    WorkOrderMaterialId = x.Id,
                    WorkOrderId = x.WorkOrderId,
                    WorkOrderNumber = x.WorkOrder.WorkOrderNumber,
                    WorkOrderTitle = x.WorkOrder.Title,
                    Warehouse = x.Warehouse.Name,
                    Material = x.Material.Name,
                    Unit = x.Material.MeasurementUnit.Symbol,
                    Quantity = x.Quantity,
                    MovementReference = x.StockMovement == null ? "" : x.StockMovement.ReferenceNumber,
                    Status = x.StockMovement == null ? "İşlemde" : "Stoktan Düşüldü",
                    Date = x.CreatedAt
                }).ToListAsync(ct);
            var reserveRows = await reserved.OrderByDescending(x => x.ReservedAt).Take(500)
                .Select(x => new WorkOrderUseRow
                {
                    WorkOrderMaterialId = 0,
                    WorkOrderId = x.WorkOrderId,
                    WorkOrderNumber = x.WorkOrder.WorkOrderNumber,
                    WorkOrderTitle = x.WorkOrder.Title,
                    Warehouse = x.Warehouse.Name,
                    Material = x.Material.Name,
                    Unit = x.Material.MeasurementUnit.Symbol,
                    Quantity = x.Quantity,
                    MovementReference = "",
                    Status = "Rezerve",
                    Date = x.ReservedAt
                }).ToListAsync(ct);
            return usedRows.Concat(reserveRows).OrderByDescending(x => x.Date).Take(500).ToList();
        }

        #endregion
    }
}
