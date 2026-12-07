using MaintenanceManagement.Application.DTOs.WarehouseOperations;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers
{
    [Area("Admin")][Authorize]
    public sealed class StockMovementController : Controller
    {
        private readonly IWarehouseOperationsService _service;
        public StockMovementController(IWarehouseOperationsService service)=>_service=service;
        private int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out int id)?id:0;
        private async Task<WarehousePageVm> Page(CancellationToken ct)
            => new WarehousePageVm{Warehouses=await _service.GetAuthorizedWarehousesAsync(CurrentUserId,ct)};
        // V42: Ambar seçilmedikçe havuz kayıtları sorgulanmaz.
        [HttpGet]
        public async Task<IActionResult> AvailableStock(
            int? warehouseId, string? search, int page=1, CancellationToken ct=default)
        {
            var vm = await Page(ct);
            vm.WarehouseId = warehouseId;
            vm.Search = search;
            if (warehouseId is > 0)
            {
                if (!vm.Warehouses.Any(w => w.Id == warehouseId.Value)) return Forbid();
                var result = await _service.GetStockAvailabilityAsync(
                    CurrentUserId, warehouseId.Value, search, page, 20, ct);
                vm.StockAvailability = result.Items;
                vm.StockAvailabilityTotal = result.TotalCount;
                vm.StockAvailabilityPage = result.Page;
                vm.StockAvailabilityPageSize = result.PageSize;
            }
            return View(vm);
        }
        [HttpGet] public IActionResult Index() => RedirectToAction(nameof(History));
        [HttpGet] public async Task<IActionResult> CreateIn(CancellationToken ct=default)=>View(await Page(ct));
        // Doğrudan stok çıkışı artık desteklenmiyor; eski bağlantılar için açıkça engellenir.
        [HttpGet] public IActionResult CreateOut() => NotFound();
        [HttpGet] public async Task<IActionResult> MaterialsByWarehouse(int warehouseId,bool onlyStocked,CancellationToken ct=default)
        {
            try { return Json(await _service.GetMaterialsForWarehouseAsync(warehouseId,CurrentUserId,onlyStocked,ct)); }
            catch(Exception ex) when(ex is ValidationException||ex is UnauthorizedAccessException)
            { return BadRequest(new {message=ex.Message}); }
        }
        [HttpPost][ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateIn(StockOperationInput input,CancellationToken ct=default)
            =>await Save(input,true,ct);
        [HttpPost][ValidateAntiForgeryToken]
        public IActionResult CreateOut(StockOperationInput input) => NotFound();
        private async Task<IActionResult> Save(StockOperationInput input,bool isIn,CancellationToken ct)
        {
            if(!ModelState.IsValid){var vm=await Page(ct);vm.StockInput=input;return View("CreateIn",vm);}
            try
            {
                var reference=await _service.StockInAsync(input,CurrentUserId,ct);
                TempData["SuccessMessage"]="İşlem tamamlandı. Referans: "+reference;
                return RedirectToAction(nameof(History));
            }
            catch(Exception ex) when(ex is ValidationException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {ModelState.AddModelError("",ex.Message);var vm=await Page(ct);vm.StockInput=input;return View("CreateIn",vm);}
        }
        [HttpGet]
        public async Task<IActionResult> History([FromQuery] MovementHistoryFilter filter, CancellationToken ct=default)
        {
            var vm = await Page(ct);
            filter ??= new MovementHistoryFilter();
            vm.HistoryFilter = filter;
            // Sayfa ilk açıldığında hiçbir ambar otomatik seçilmez ve hareket sorgusu çalışmaz.
            if (filter.WarehouseId is > 0)
            {
                // Ambar seçimi sadece görsel bir filtre değildir; sunucuda da doğrulanır.
                if (!vm.Warehouses.Any(w => w.Id == filter.WarehouseId.Value)) return Forbid();
                var result = await _service.GetMovementHistoryAsync(CurrentUserId, filter, ct);
                vm.Movements = result.Items;
                vm.HistoryTotalCount = result.TotalCount;
                vm.HistoryPage = result.Page;
                vm.HistoryPageSize = result.PageSize;
            }
            return View(vm);
        }
        // İş emri detay ekranından POST edilir. JSON veya klasik form ile uyumludur.
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UseForWorkOrder(
            WorkOrderMaterialUsageInput input, CancellationToken ct = default)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try
            {
                string reference = await _service.ConsumeForWorkOrderAsync(input, CurrentUserId, ct);
                TempData["SuccessMessage"] = "İş emri malzeme kullanımı kaydedildi: " + reference;
                return RedirectToAction(nameof(WorkOrderUsages));
            }
            catch (Exception ex) when (ex is ValidationException ||
                ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                ModelState.AddModelError("", ex.Message);
                return BadRequest(ModelState);
            }
        }
        [HttpGet]
        public async Task<IActionResult> WorkOrderUsages(int? warehouseId, string? search, CancellationToken ct=default)
        {
            var vm = await Page(ct);
            vm.WarehouseId = warehouseId;
            vm.Search = search;
            // Kullanıcı ambar seçmeden hiçbir rezervasyon/tüketim kaydı yüklenmez.
            if (warehouseId is > 0)
            {
                if (!vm.Warehouses.Any(w => w.Id == warehouseId.Value)) return Forbid();
                vm.WorkOrders = await _service.GetWorkOrderUsesForWarehouseAsync(
                    CurrentUserId, warehouseId.Value, search, ct);
            }
            return View(vm);
        }
    }
}
