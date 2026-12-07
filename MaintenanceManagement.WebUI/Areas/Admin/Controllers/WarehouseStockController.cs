using MaintenanceManagement.Application.DTOs.WarehouseOperations;
using MaintenanceManagement.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize]
    public sealed class WarehouseStockController : Controller
    {
        private readonly IWarehouseOperationsService _service;
        public WarehouseStockController(IWarehouseOperationsService service) => _service = service;
        private int CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        private async Task<WarehousePageVm> BuildPageAsync(int? warehouseId, CancellationToken ct)
        {
            var warehouses = await _service.GetAuthorizedWarehousesAsync(CurrentUserId, ct);
            var vm = new WarehousePageVm { WarehouseId = warehouseId, Warehouses = warehouses };
            if (!warehouseId.HasValue) return vm; // Ambar seçilmeden veri yükleme.
            if (!warehouses.Any(x => x.Id == warehouseId.Value))
                throw new UnauthorizedAccessException("Bu ambar için görüntüleme yetkiniz bulunmuyor.");
            vm.Stocks = await _service.GetStocksAsync(CurrentUserId, warehouseId.Value, ct);
            return vm;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? warehouseId, CancellationToken ct = default)
        {
            try { return View(await BuildPageAsync(warehouseId, ct)); }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }

        [HttpGet]
        public async Task<IActionResult> CriticalStocks(int? warehouseId, CancellationToken ct = default)
        {
            try { return View(await BuildPageAsync(warehouseId, ct)); }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }

        // Harici Excel kütüphanesi olmadan geçerli Office Open XML (.xlsx) üretir.
        // Yalnızca kullanıcının görmeye yetkili olduğu, seçili ambardaki kayıtları dışa aktarır.
        [HttpGet]
        public async Task<IActionResult> ExportExcel(int? warehouseId, bool criticalOnly = false, CancellationToken ct = default)
        {
            if (!warehouseId.HasValue) return BadRequest("Önce yetkili olduğunuz bir ambar seçiniz.");
            WarehousePageVm vm;
            try { vm = await BuildPageAsync(warehouseId, ct); }
            catch (UnauthorizedAccessException) { return Forbid(); }
            var rows = criticalOnly ? vm.Stocks.Where(x => x.IsCritical) : vm.Stocks.AsEnumerable();
            var data = WriteXlsx(rows.ToList());
            var type = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            return File(data, type, $"Stok_Raporu_{warehouseId.Value}_{(criticalOnly ? "Kritik" : "Tum")}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
        }

        // Yazdırma ekranı; tarayıcıdan 'PDF olarak kaydet' seçilir.
        // Ek NuGet/PDF kütüphanesi gerektirmez.
        [HttpGet]
        public async Task<IActionResult> PrintPdf(int? warehouseId, bool criticalOnly = false, CancellationToken ct = default)
        {
            if (!warehouseId.HasValue) return BadRequest("Önce yetkili olduğunuz bir ambar seçiniz.");
            try
            {
                var vm = await BuildPageAsync(warehouseId, ct);
                ViewData["CriticalOnly"] = criticalOnly;
                return View(vm);
            }
            catch (UnauthorizedAccessException) { return Forbid(); }
        }

        private static byte[] WriteXlsx(IReadOnlyList<StockRow> data)
        {
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            var sheetData = new XElement(ns + "sheetData");
            var columns = new[] { "Ambar", "Malzeme", "Mevcut Stok", "Ölçü Birimi", "Minimum Stok", "Durum" };
            var header = new XElement(ns + "row", new XAttribute("r", 1));
            for (var c = 0; c < columns.Length; c++) header.Add(TextCell(ns, c, 1, columns[c]));
            sheetData.Add(header);
            for (var i = 0; i < data.Count; i++)
            {
                var item = data[i]; var r = i + 2;
                sheetData.Add(new XElement(ns + "row", new XAttribute("r", r),
                    TextCell(ns, 0, r, item.Warehouse), TextCell(ns, 1, r, item.Material),
                    NumberCell(ns, 2, r, item.Quantity), TextCell(ns, 3, r, item.Unit),
                    NumberCell(ns, 4, r, item.Minimum), TextCell(ns, 5, r, item.IsCritical ? "Kritik" : "Normal")));
            }
            var worksheet = new XDocument(new XElement(ns + "worksheet",
                new XElement(ns + "cols", new XElement(ns + "col", new XAttribute("min", 1), new XAttribute("max", 2), new XAttribute("width", 33), new XAttribute("customWidth", 1)), new XElement(ns + "col", new XAttribute("min", 3), new XAttribute("max", 6), new XAttribute("width", 19), new XAttribute("customWidth", 1))), sheetData));
            var workbook = new XDocument(new XElement(ns + "workbook", new XAttribute(XNamespace.Xmlns + "r", rel),
                new XElement(ns + "sheets", new XElement(ns + "sheet", new XAttribute("name", "Stok Raporu"), new XAttribute("sheetId", 1), new XAttribute(rel + "id", "rId1")))));
            using var ms = new MemoryStream();
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                Put(archive, "[Content_Types].xml", new XDocument(new XElement(XNamespace.Get("http://schemas.openxmlformats.org/package/2006/content-types") + "Types",
                    new XElement(XNamespace.Get("http://schemas.openxmlformats.org/package/2006/content-types") + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(XNamespace.Get("http://schemas.openxmlformats.org/package/2006/content-types") + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                    new XElement(XNamespace.Get("http://schemas.openxmlformats.org/package/2006/content-types") + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                    new XElement(XNamespace.Get("http://schemas.openxmlformats.org/package/2006/content-types") + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));
                XNamespace pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
                Put(archive, "_rels/.rels", new XDocument(new XElement(pkg + "Relationships", new XElement(pkg + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), new XAttribute("Target", "xl/workbook.xml")))));
                Put(archive, "xl/_rels/workbook.xml.rels", new XDocument(new XElement(pkg + "Relationships", new XElement(pkg + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"), new XAttribute("Target", "worksheets/sheet1.xml")))));
                Put(archive, "xl/workbook.xml", workbook);
                Put(archive, "xl/worksheets/sheet1.xml", worksheet);
            }
            return ms.ToArray();
        }
        private static XElement TextCell(XNamespace n, int col, int row, string value) =>
            new XElement(n + "c", new XAttribute("r", $"{(char)('A' + col)}{row}"), new XAttribute("t", "inlineStr"), new XElement(n + "is", new XElement(n + "t", value ?? "")));
        private static XElement NumberCell(XNamespace n, int col, int row, decimal number) =>
            new XElement(n + "c", new XAttribute("r", $"{(char)('A' + col)}{row}"), new XElement(n + "v", number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        private static void Put(ZipArchive archive, string name, XDocument doc)
        {
            var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(doc.ToString(SaveOptions.DisableFormatting));
        }
    }
}
