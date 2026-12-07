using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrderExecution;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.WebUI.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize]
public sealed class WorkOrderExecutionController : Controller
{
    private readonly IWorkOrderExecutionService _execution;
    private readonly IWorkOrderV20Service _detail;
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _hosting;
    private int Actor=>int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)&&id>0?
        id:throw new UnauthorizedAccessException("Oturum kullanıcı bilgisi bulunamadı.");
    public WorkOrderExecutionController(IWorkOrderExecutionService execution,IWorkOrderV20Service detail,
        ApplicationDbContext db,IWebHostEnvironment hosting)
    {_execution=execution;_detail=detail;_db=db;_hosting=hosting;}
    private IActionResult Back(int id,int step) => RedirectToAction("Details","WorkOrderV20",new{area="Admin",id,step});
    private async Task<IActionResult> Execute(int id,int step,Func<Task> call,int nextStep=0)
    {
        var success=false;
        try{await call();TempData["Success"]="İşlem başarıyla kaydedildi.";success=true;}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex) when(ex is ValidationException or InvalidOperationException or ArgumentException)
        {TempData["Error"]=ex.Message;}
        return Back(id,success && nextStep>=1 && nextStep<=7?nextStep:step);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Labor(LaborEntryCommand input,CancellationToken ct)=>
        Execute(input.WorkOrderId,2,()=>_execution.AddLaborAsync(input,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> LaborBatch(LaborBatchCommand input,int nextStep,CancellationToken ct)=>
        Execute(input.WorkOrderId,2,()=>_execution.SaveLaborBatchAsync(input,Actor,ct),nextStep);
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> UpdateLabor(int id,int laborId,decimal hours,CancellationToken ct) =>
        Execute(id,2,()=>_execution.UpdateLaborAsync(id,laborId,hours,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteLabor(int id,int laborId,CancellationToken ct) =>
        Execute(id,2,()=>_execution.DeleteLaborAsync(id,laborId,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> RemoveAsset(int id,int assetId,CancellationToken ct) =>
        Execute(id,4,()=>_execution.RemoveAssetAsync(id,assetId,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Explanation(int id,string explanation,int nextStep,CancellationToken ct)=>
        Execute(id,5,()=>_execution.SaveExplanationAsync(id,explanation,Actor,ct),nextStep);
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Asset(AssetWorkCommand input,int nextStep,CancellationToken ct)=>
        Execute(input.WorkOrderId,4,()=>_execution.AddAssetAsync(input,Actor,ct),nextStep);
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Diagnosis(DiagnosisCommand input,int nextStep,CancellationToken ct)=>
        Execute(input.WorkOrderId,6,()=>_execution.SaveDiagnosisAsync(input,Actor,ct),nextStep);
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Submit(int id,CancellationToken ct)=>
        Execute(id,7,()=>_execution.SubmitAsync(id,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Approve(int id,CancellationToken ct)=>
        Execute(id,7,()=>_execution.ApproveAsync(id,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Return(int id,string reason,CancellationToken ct)=>
        Execute(id,7,()=>_execution.ReturnAsync(id,Actor,reason,ct));
    // V31: Malzeme ekleme artık stok çıkışı değil, rezervasyondur.
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> ReserveMaterial(int id,int warehouseId,int materialId,decimal quantity,CancellationToken ct) =>
        Execute(id,3,()=>_execution.ReserveMaterialAsync(id,warehouseId,materialId,quantity,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> UpdateReservation(int id,int reservationId,decimal quantity,CancellationToken ct) =>
        Execute(id,3,()=>_execution.UpdateReservedMaterialAsync(id,reservationId,quantity,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteReservation(int id,int reservationId,CancellationToken ct) =>
        Execute(id,3,()=>_execution.DeleteReservedMaterialAsync(id,reservationId,Actor,ct));
    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Material(int id,int warehouseId,int materialId,decimal quantity,int nextStep,CancellationToken ct) =>
        Execute(id,3,()=>_execution.ReserveMaterialAsync(id,warehouseId,materialId,quantity,Actor,ct));
    [HttpGet]
    public async Task<IActionResult> WarehouseMaterials(int id,int warehouseId,
        [FromServices] IWarehouseOperationsService warehouse,CancellationToken ct)
    {
        var vm=await _execution.GetAsync(id,Actor,ct);
        if(!vm.CanEdit || !vm.Warehouses.Any(x=>x.Id==warehouseId))return Forbid();
        var materials=await warehouse.GetMaterialsForWarehouseAsync(warehouseId,Actor,true,ct);
        var stock=await _db.WarehouseStocks.AsNoTracking().Where(x=>x.WarehouseId==warehouseId)
            .Select(x=>new{x.MaterialId,x.Quantity}).ToListAsync(ct);
        var reserved=await _db.WorkOrderMaterialReservations.AsNoTracking()
            .Where(x=>x.WarehouseId==warehouseId && x.IsActive &&
                x.WorkOrder.Status!=MaintenanceManagement.Domain.Enums.WorkStatusEnum.Cancelled &&
                x.WorkOrder.Status!=MaintenanceManagement.Domain.Enums.WorkStatusEnum.Completed)
            .GroupBy(x=>x.MaterialId)
            .Select(x=>new{MaterialId=x.Key,Quantity=x.Sum(v=>v.Quantity)}).ToListAsync(ct);
        return Json(materials.Select(x=>new{id=x.Id,text=x.Text,
            available=(stock.FirstOrDefault(s=>s.MaterialId==x.Id)?.Quantity??0m)-
                      (reserved.FirstOrDefault(r=>r.MaterialId==x.Id)?.Quantity??0m)})
            .Where(x=>x.available>0));
    }

    // V33: Mevcut Assets/Index.cshtml değişmeden, seçimden sonra gerçek
    // organizasyon / barkod / zimmet ayrıntılarını getirir.
    [HttpGet]
    public async Task<IActionResult> AssetSelectionInfo(int id,int assetId,CancellationToken ct)
    {
        if (assetId <= 0) return BadRequest();
        var vm = await _execution.GetAsync(id,Actor,ct);
        // Ekrana erişimi olmayan biri demirbaş verisini sorgulayamaz.
        var hasAccess = vm.WorkOrderId == id;
        if (!hasAccess) return Forbid();
        var asset = await _db.Assets.AsNoTracking()
            .Where(x => x.Id == assetId &&
                x.Status == MaintenanceManagement.Domain.Enums.AssetStatusEnum.Active)
            .Select(x => new {
                x.Id,
                x.Name,
                Barcode = x.BarcodeNumber,
                ResponsibleUnit = x.Unit.Name,
                UsingUnit = x.UsingUnit != null ? x.UsingUnit.Name : null,
                AssignedUser = x.AssetUsers
                    .Where(au => au.EndDate == null)
                    .OrderByDescending(au => au.StartDate)
                    .Select(au => au.User.FirstName + " " + au.User.LastName)
                    .FirstOrDefault()
            }).FirstOrDefaultAsync(ct);
        if (asset == null) return NotFound();
        return Json(new {
            id = asset.Id,
            name = asset.Name,
            barcode = asset.Barcode,
            responsibleUnit = asset.ResponsibleUnit,
            usingUnit = asset.UsingUnit,
            assignedUser = asset.AssignedUser
        });
    }

    private string FileRoot=>Path.Combine(_hosting.ContentRootPath,"App_Data","WorkOrderExecutionFiles");
    private static string ContentType(string ext)=>ext switch{
        ".pdf"=>"application/pdf", ".png"=>"image/png", ".jpg" or ".jpeg"=>"image/jpeg",_=>"application/octet-stream"};
    [HttpPost,ValidateAntiForgeryToken]
    [RequestSizeLimit(10*1024*1024+65536)]
    public async Task<IActionResult> Upload(int id,IFormFile? file,int nextStep,CancellationToken ct)
    {
        var success=false;
        try{
            await _execution.EnsureWritableAsync(id,Actor,ct);
            if(file==null || file.Length==0 || file.Length>10*1024*1024)
                throw new ValidationException("En fazla 10 MB büyüklüğünde bir dosya seçiniz.");
            var ext=Path.GetExtension(file.FileName).ToLowerInvariant();
            if(ext is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
                throw new ValidationException("PDF, JPG veya PNG dosyası seçiniz.");
            var signature=new byte[8];
            await using(var stream=file.OpenReadStream()){
                var n=await stream.ReadAsync(signature.AsMemory(),ct);
                bool ok=ext switch{
                    ".pdf"=>n>=5&&signature[0]==37&&signature[1]==80&&signature[2]==68&&signature[3]==70&&signature[4]==45,
                    ".jpg" or ".jpeg"=>n>=3&&signature[0]==255&&signature[1]==216&&signature[2]==255,
                    ".png"=>n==8&&signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}),_=>false};
                if(!ok)throw new ValidationException("Dosyanın içeriği uzantısıyla uyumlu değil.");
            }
            if(await _db.WorkOrderFiles.CountAsync(x=>x.WorkOrderId==id,ct)>=10)
                throw new ValidationException("Bir iş emrine en fazla 10 gerçekleştirme belgesi eklenebilir.");
            var stored=Guid.NewGuid().ToString("N")+ext;
            var directory=Path.Combine(FileRoot,id.ToString());Directory.CreateDirectory(directory);
            var path=Path.Combine(directory,stored);
            try{
                await using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                    await file.CopyToAsync(target,ct);
                _db.WorkOrderFiles.Add(new WorkOrderFile{
                    WorkOrderId=id,UploadedByUserId=Actor,FileName=Path.GetFileName(file.FileName),
                    FilePath=path,ContentType=ContentType(ext),FileSizeBytes=file.Length});
                _db.WorkOrderActions.Add(new WorkOrderAction{
                    WorkOrderId=id,PerformedByUserId=Actor,Description="Çalışma belgesi eklendi: "+Path.GetFileName(file.FileName),
                    PerformedAt=DateTime.UtcNow});
                await _db.SaveChangesAsync(ct);
            }catch{if(System.IO.File.Exists(path))System.IO.File.Delete(path);throw;}
            TempData["Success"]="Belge kaydedildi.";
            success=true;
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex) when(ex is ValidationException or InvalidOperationException or ArgumentException)
        {TempData["Error"]=ex.Message;}
        return Back(id,success && nextStep>=1 && nextStep<=7?nextStep:1);
    }
    // V32: Birden çok belgeyi Ekle ile tek seferde kaydeder.
    // Her dosyanın boyutu, imzası ve dosya tipi ayrı doğrulanır.
    [HttpPost,ValidateAntiForgeryToken]
    [RequestSizeLimit(55L*1024*1024)]
    public async Task<IActionResult> UploadMany(int id,List<IFormFile>? files,int nextStep,CancellationToken ct)
    {
        var savedPaths=new List<string>();
        var success=false;
        try
        {
            await _execution.EnsureWritableAsync(id,Actor,ct);
            if(files==null || files.Count==0 || files.Count>5)
                throw new ValidationException("Bir defada 1–5 belge seçiniz.");
            var existing=await _db.WorkOrderFiles.CountAsync(x=>x.WorkOrderId==id,ct);
            if(existing+files.Count>10)
                throw new ValidationException("Bir iş emrine en fazla 10 belge eklenebilir.");
            var records=new List<WorkOrderFile>();
            foreach(var file in files)
            {
                if(file==null || file.Length<=0 || file.Length>10L*1024*1024)
                    throw new ValidationException("Her belge en fazla 10 MB olabilir.");
                var name=Path.GetFileName(file.FileName);
                if(name.Length==0 || name.Length>255)
                    throw new ValidationException("Dosya adı geçersiz veya çok uzun.");
                var ext=Path.GetExtension(name).ToLowerInvariant();
                if(ext is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
                    throw new ValidationException("Yalnızca PDF, JPG, JPEG ve PNG yüklenebilir.");
                var signature=new byte[8];
                await using(var read=file.OpenReadStream())
                {
                    var n=await read.ReadAsync(signature.AsMemory(),ct);
                    var ok=ext switch
                    {
                        ".pdf"=>n>=5&&signature[0]==37&&signature[1]==80&&signature[2]==68&&signature[3]==70&&signature[4]==45,
                        ".jpg" or ".jpeg"=>n>=3&&signature[0]==255&&signature[1]==216&&signature[2]==255,
                        ".png"=>n==8&&signature.SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}),
                        _=>false
                    };
                    if(!ok)throw new ValidationException("Dosya içeriği uzantıyla uyuşmuyor: "+name);
                }
                var dir=Path.Combine(FileRoot,id.ToString());
                Directory.CreateDirectory(dir);
                var target=Path.Combine(dir,Guid.NewGuid().ToString("N")+ext);
                await using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                    await file.CopyToAsync(output,ct);
                savedPaths.Add(target);
                records.Add(new WorkOrderFile {WorkOrderId=id,UploadedByUserId=Actor,
                    FileName=name,FilePath=target,ContentType=ContentType(ext),FileSizeBytes=file.Length});
            }
            // Tek DB işlemi: bütün belgeler ve hareketler birlikte kaydedilir.
            _db.WorkOrderFiles.AddRange(records);
            _db.WorkOrderActions.Add(new WorkOrderAction {WorkOrderId=id,
                PerformedByUserId=Actor,PerformedAt=DateTime.UtcNow,
                Description=$"{records.Count} çalışma belgesi eklendi."});
            await _db.SaveChangesAsync(ct);
            TempData["Success"]=$"{records.Count} belge eklendi.";
            success=true;
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex) when(ex is ValidationException or InvalidOperationException or ArgumentException)
        {
            _db.ChangeTracker.Clear();
            foreach(var path in savedPaths)if(System.IO.File.Exists(path))System.IO.File.Delete(path);
            TempData["Error"]=ex.Message;
        }
        return Back(id, success && nextStep == 2 ? 2 : 1);
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFile(int id,int fileId,CancellationToken ct)
    {
        try
        {
            await _execution.EnsureWritableAsync(id,Actor,ct);
            var file=await _db.WorkOrderFiles.SingleOrDefaultAsync(x=>x.WorkOrderId==id && x.Id==fileId,ct);
            if(file==null)throw new ValidationException("Belge bulunamadı.");
            if(file.UploadedByUserId!=Actor)throw new UnauthorizedAccessException("Yalnızca kendi yüklediğiniz belgeyi kaldırabilirsiniz.");
            var root=Path.GetFullPath(Path.Combine(FileRoot,id.ToString()))+Path.DirectorySeparatorChar;
            var path=Path.GetFullPath(file.FilePath);
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))return Forbid();
            _db.WorkOrderFiles.Remove(file);
            _db.WorkOrderActions.Add(new WorkOrderAction{
                WorkOrderId=id,PerformedByUserId=Actor,PerformedAt=DateTime.UtcNow,
                Description="Yanlış yüklenen çalışma belgesi kaldırıldı: "+file.FileName});
            await _db.SaveChangesAsync(ct);
            if(System.IO.File.Exists(path))System.IO.File.Delete(path);
            TempData["Success"]="Belge kaldırıldı.";
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(Exception ex) when(ex is ValidationException or InvalidOperationException or ArgumentException){TempData["Error"]=ex.Message;}
        return Back(id,1);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id,int fileId,CancellationToken ct)
    {
        if(await _detail.DetailsAsync(Actor,id,ct)==null)return NotFound();
        var item=await _db.WorkOrderFiles.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==fileId && x.WorkOrderId==id,ct);
        if(item==null || !System.IO.File.Exists(item.FilePath))return NotFound();
        // DB'de tutulan dosya yolu, yalnızca bu iş emrinin özel klasörü içinde olmalıdır.
        var root=Path.GetFullPath(Path.Combine(FileRoot,id.ToString()))+Path.DirectorySeparatorChar;
        var path=Path.GetFullPath(item.FilePath);
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))return Forbid();
        // Görüntüleme: indirme dosya adı parametresi verilmez, tarayıcı içinde açılır.
        Response.Headers["X-Content-Type-Options"]="nosniff";
        Response.Headers["Content-Disposition"]="inline";
        return PhysicalFile(path,item.ContentType??"application/octet-stream");
    }
}
