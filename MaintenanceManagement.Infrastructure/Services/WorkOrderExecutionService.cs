using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WarehouseOperations;
using MaintenanceManagement.Application.DTOs.WorkOrderExecution;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>
/// İş emri gerçekleştirme. Stok tüketimi WarehouseOperationsService üzerinden yapılır;
/// Development test modunda şef/ustabaşı rol denetimi geçici atlanabilir;
/// diğer ortamlarda mevcut rol denetimi uygulanır.
/// </summary>
public sealed class WorkOrderExecutionService : IWorkOrderExecutionService
{
    private readonly ApplicationDbContext _db;
    private readonly IWarehouseOperationsService _warehouses;
    private readonly IWorkFailureCatalogService _failureCatalog;
    private readonly IWorkOrderV20Service _details;
    private readonly IHostEnvironment _host;
    private readonly IConfiguration _configuration;
    private bool AssumeAdmin => WorkOrderTestMode.AssumeAdmin(_host, _configuration);
    private static readonly string[] ChiefRoleCodes = { "SEF", "ŞEF", "BIRIM_SEFI", "BIRIM_YONETICISI", "UNIT_MANAGER", "CHIEF" };
    private static readonly string[] ForemanRoleCodes = { "USTABASI", "USTABAŞI", "FOREMAN" };
    public WorkOrderExecutionService(ApplicationDbContext db,IWarehouseOperationsService warehouses,
        IWorkOrderV20Service details,IHostEnvironment host,IConfiguration configuration,
        IWorkFailureCatalogService failureCatalog)
    { _db=db; _warehouses=warehouses; _details=details; _host=host; _configuration=configuration; _failureCatalog=failureCatalog; }

    private async Task<WorkOrder> VisibleOrderAsync(int id,int actor,CancellationToken ct)
    {
        if (id <= 0 || actor <= 0) throw new ValidationException("İş emri veya kullanıcı geçersiz.");
        // Var olan detay erişim kontrolünü her işlemde tekrar kullan.
        if (await _details.DetailsAsync(actor,id,ct) == null)
            throw new ValidationException("İş emri bulunamadı.");
        return await _db.WorkOrders.SingleAsync(x=>x.Id==id,ct);
    }
    private Task<bool> AssignedAsync(int id,int actor,CancellationToken ct) =>
        _db.WorkOrderPersonnels.AsNoTracking().AnyAsync(x=>x.WorkOrderId==id &&
          x.IsActive && !x.ReleasedAt.HasValue && x.TeamMember.UserId==actor &&
          x.TeamMember.IsActive && !x.TeamMember.LeftAt.HasValue &&
          x.TeamMember.Team.IsActive && x.TeamMember.User.IsActive &&
          x.TeamMember.User.HasSystemAccess,ct);

    private async Task<bool> HasRoleAsync(int actor,int unit,string[] codes,CancellationToken ct)
    {
        // GEÇİCİ TEST MODU: yalnızca Development ortamında rol kaydı aranmaz.
        // Geçerli, aktif ve sistem erişimi bulunan kullanıcı kontrolü korunur.
        if (AssumeAdmin)
            return await _db.Users.AsNoTracking().AnyAsync(x=>x.Id==actor &&
                x.IsActive && x.HasSystemAccess,ct);
        var userUnit=await _db.Users.AsNoTracking().Where(x=>x.Id==actor && x.IsActive && x.HasSystemAccess)
            .Select(x=>x.PrimaryUnitId).SingleOrDefaultAsync(ct);
        if (userUnit!=unit) return false;
        var roleCodes=await _db.UserUnitRoles.AsNoTracking().Where(x=>x.UserId==actor &&
                x.IsActive && x.Role.IsActive && (x.Role.UnitId==null || x.Role.UnitId==unit))
            .Select(x=>x.Role.Code).ToListAsync(ct);
        return roleCodes.Any(x=>codes.Contains((x??"").Trim().ToUpperInvariant(),StringComparer.OrdinalIgnoreCase));
    }

    private async Task<bool> ReturnedAsync(int id,CancellationToken ct)
    {
        var last=await _db.WorkOrderStatusHistories.AsNoTracking().Where(x=>x.WorkOrderId==id)
            .OrderByDescending(x=>x.ChangedAt).ThenByDescending(x=>x.Id)
            .Select(x=>new {x.PreviousStatus,x.NewStatus}).FirstOrDefaultAsync(ct);
        return last?.PreviousStatus==WorkStatusEnum.PendingApproval && last.NewStatus==WorkStatusEnum.InProgress;
    }
    private async Task<WorkOrder> WritableAsync(int id,int actor,CancellationToken ct)
    {
        var order=await VisibleOrderAsync(id,actor,ct);
        if (order.Status!=WorkStatusEnum.InProgress || !await AssignedAsync(id,actor,ct))
            throw new UnauthorizedAccessException("Çalışma kaydı yalnızca devam eden işin aktif görevli personeli tarafından yapılabilir.");
        if (await ReturnedAsync(id,ct) && !await HasRoleAsync(actor,order.ResponsibleUnitId,ForemanRoleCodes,ct))
            throw new UnauthorizedAccessException("İade edilmiş iş emrinde yalnızca yetkili ustabaşı çalışmaya devam edebilir.");
        return order;
    }
    public async Task EnsureWritableAsync(int id,int actor,CancellationToken ct=default) =>
        _=await WritableAsync(id,actor,ct);

    private async Task<WorkOrder> ChiefOrderAsync(int id,int actor,CancellationToken ct)
    {
        var order=await VisibleOrderAsync(id,actor,ct);
        if(!await HasRoleAsync(actor,order.ResponsibleUnitId,ChiefRoleCodes,ct))
            throw new UnauthorizedAccessException("İş emrini yalnızca kendi biriminin yetkili şefi onaylayabilir veya iade edebilir.");
        return order;
    }

    public async Task<WorkOrderExecutionVm> GetAsync(int id,int actor,CancellationToken ct=default)
    {
        var order=await VisibleOrderAsync(id,actor,ct);
        var assigned=await AssignedAsync(id,actor,ct);
        var returned=await ReturnedAsync(id,ct);
        var canEdit=order.Status==WorkStatusEnum.InProgress && assigned &&
            (!returned || await HasRoleAsync(actor,order.ResponsibleUnitId,ForemanRoleCodes,ct));
        var canApprove=order.Status==WorkStatusEnum.PendingApproval &&
            await HasRoleAsync(actor,order.ResponsibleUnitId,ChiefRoleCodes,ct);
        var vm=new WorkOrderExecutionVm { WorkOrderId=id,CanEdit=canEdit,CanApprove=canApprove,
            IsReturned=returned,CanView=true,DefaultAssetId=order.AssetId };
        vm.AssignedMembers=await _db.WorkOrderPersonnels.AsNoTracking()
            .Where(x=>x.WorkOrderId==id && x.IsActive && x.ReleasedAt==null &&
                 x.TeamMember.IsActive && x.TeamMember.LeftAt==null && x.TeamMember.User.IsActive)
            .OrderBy(x=>x.TeamMember.User.FirstName)
            .Select(x=>new ExecutionOption { Id=x.TeamMemberId,
                Name=x.TeamMember.User.FirstName+" "+x.TeamMember.User.LastName }).ToListAsync(ct);
        if(canEdit)
        {
            // İş emri gerçekleştirme için TEST modunda dahi yalnızca PERSONELİN
            // fiilen görevlendirildiği aktif ambarlar gösterilir.
            var assignedWarehouseIds = await _db.WarehousePersonnels.AsNoTracking()
                .Where(x=>x.UserId==actor && x.User.IsActive && x.Warehouse.IsActive)
                .Select(x=>x.WarehouseId).Distinct().ToListAsync(ct);
            vm.Warehouses=(await _warehouses.GetAuthorizedWarehousesAsync(actor,ct))
                .Where(x=>assignedWarehouseIds.Contains(x.Id))
                .Select(x=>new ExecutionOption {Id=x.Id,Name=x.Text}).ToList();
        }
        // Aynı veri kaynağı: İş Emri Parametreleri > Arıza Sebepleri/Sonuçları.
        // Katalog, eski FK ilişkisinin aktif olup olmadığını da denetler.
        // Sadece link tablosuyla INNER JOIN yapmak geçerli eski ilişkileri kaybettiriyordu.
        vm.Assets=await _db.Assets.AsNoTracking()
            .Where(x=>x.Status==AssetStatusEnum.Active)
            .OrderBy(x=>x.Name)
            .Select(x=>new ExecutionOption {Id=x.Id,Name=x.Name+" (Barkod: "+(x.BarcodeNumber??"-")+")"})
            .Take(1000).ToListAsync(ct);
        var allowedReasons=await _failureCatalog.GetActiveReasonsForSubTypeAsync(order.WorkSubTypeId,ct);
        vm.Reasons=allowedReasons.Select(x=>new ExecutionOption{Id=x.Id,Name=x.Name})
            .OrderBy(x=>x.Name).ToList();
        foreach(var reason in allowedReasons)
        {
            var allowedResults=await _failureCatalog.GetActiveResultsForReasonAsync(reason.Id,ct);
            vm.Results.AddRange(allowedResults.Select(x=>new ExecutionOption{
                Id=x.Id,Name=x.Name,ParentId=reason.Id}));
        }
        vm.Labor=await (from e in _db.WorkOrderLaborEntries.AsNoTracking()
            join m in _db.TeamMembers.AsNoTracking() on e.TeamMemberId equals m.Id
            where e.WorkOrderId==id
            orderby e.WorkedAt descending
            select new ExecutionLaborRow {Id=e.Id,CanManage=canEdit && e.RecordedByUserId==actor,TeamMemberId=e.TeamMemberId,
                Person=m.User.FirstName+" "+m.User.LastName,Minutes=e.Minutes,Date=e.WorkedAt,Note=e.Note})
            .ToListAsync(ct);
        vm.AssetWorks=await (from w in _db.WorkOrderAssetWorks.AsNoTracking()
            join a in _db.Assets.AsNoTracking() on w.AssetId equals a.Id
            where w.WorkOrderId==id
            orderby w.WorkedAt descending
            select new ExecutionAssetRow {AssetId=w.AssetId,Asset=a.Name,Description=w.Description})
            .ToListAsync(ct);
        vm.Materials=await _db.WorkOrderMaterials.AsNoTracking().Where(x=>x.WorkOrderId==id)
            .OrderByDescending(x=>x.Id).Select(x=>new ExecutionMaterialRow{
                Material=x.Material.Name,Warehouse=x.Warehouse.Name,Quantity=x.Quantity,
                Reference=x.StockMovement==null?null:x.StockMovement.ReferenceNumber}).ToListAsync(ct);
        vm.ReservedMaterials=await _db.WorkOrderMaterialReservations.AsNoTracking()
            .Where(x=>x.WorkOrderId==id && x.IsActive)
            .OrderBy(x=>x.Id)
            .Select(x=>new ExecutionReservedMaterialRow{
                Id=x.Id,WarehouseId=x.WarehouseId,MaterialId=x.MaterialId,
                Warehouse=x.Warehouse.Name,Material=x.Material.Name,Quantity=x.Quantity,
                CanChange=canEdit && x.ReservedByUserId==actor})
            .ToListAsync(ct);
        vm.Files=await _db.WorkOrderFiles.AsNoTracking().Where(x=>x.WorkOrderId==id)
            .OrderByDescending(x=>x.Id).Select(x=>new ExecutionFileRow{Id=x.Id,FileName=x.FileName,Size=x.FileSizeBytes,CanDelete=canEdit && x.UploadedByUserId==actor}).ToListAsync(ct);
        var diagnosis=await _db.WorkOrderDiagnoses.AsNoTracking().Where(x=>x.WorkOrderId==id)
            .Select(x=>new {x.Explanation,Reason=x.WorkFailureReasonId,Result=x.WorkResolutionResultId}).SingleOrDefaultAsync(ct);
        vm.Explanation = diagnosis?.Explanation ?? order.ResultDescription;
        if(diagnosis!=null){
            vm.SelectedReasonId=diagnosis.Reason;
            vm.SelectedResultId=diagnosis.Result;
            vm.ReasonName=vm.Reasons.FirstOrDefault(x=>x.Id==diagnosis.Reason)?.Name;
            vm.ResultName=vm.Results.FirstOrDefault(x=>x.Id==diagnosis.Result)?.Name;}
        return vm;
    }

    private void Action(int id,int actor,string description,int minutes=0)
    {
        _db.WorkOrderActions.Add(new WorkOrderAction {WorkOrderId=id,PerformedByUserId=actor,
            Description=description,PerformedAt=DateTime.UtcNow,LaborMinutes=minutes});
    }
    public async Task AddLaborAsync(LaborEntryCommand cmd,int actor,CancellationToken ct=default)
    {
        Validator.ValidateObject(cmd,new ValidationContext(cmd),true);
        await WritableAsync(cmd.WorkOrderId,actor,ct);
        if(!await _db.WorkOrderPersonnels.AsNoTracking().AnyAsync(x=>x.WorkOrderId==cmd.WorkOrderId &&
            x.TeamMemberId==cmd.TeamMemberId && x.IsActive && x.ReleasedAt==null &&
            x.TeamMember.IsActive && x.TeamMember.LeftAt==null,ct))
            throw new ValidationException("Personel iş emrine aktif olarak atanmış değil.");
        var minutes = (int)Math.Round(cmd.Hours * 60m,0,MidpointRounding.AwayFromZero);
        if(minutes < 1 || minutes > 1440) throw new ValidationException("Çalışma süresi geçersiz.");
        _db.WorkOrderLaborEntries.Add(new WorkOrderLaborEntry{WorkOrderId=cmd.WorkOrderId,
            TeamMemberId=cmd.TeamMemberId,Minutes=minutes,RecordedByUserId=actor,
            Note=cmd.Note?.Trim(),WorkedAt=DateTime.UtcNow});
        // LaborMinutes yalnızca kişi bazlı yeni tabloda tutulur; iki kez toplamayı önle.
        Action(cmd.WorkOrderId,actor,$"Görevli personel için {minutes} dakika çalışma kaydedildi.");
        await _db.SaveChangesAsync(ct);
    }
    // Tek formda seçilen bütün aktif takım üyelerinin saatlerini atomik kaydet.
    // V37: Saat kaydını aynı satır üzerinde düzelt; ikinci bir çalışma kaydı üretme.
    public async Task UpdateLaborAsync(int orderId,int laborId,decimal hours,int actor,CancellationToken ct=default)
    {
        await WritableAsync(orderId,actor,ct);
        if(hours<0.25m || hours>24m) throw new ValidationException("Süre 0,25 ile 24 saat arasında olmalıdır.");
        var entry=await _db.WorkOrderLaborEntries.SingleOrDefaultAsync(x=>x.Id==laborId && x.WorkOrderId==orderId,ct);
        if(entry==null) throw new ValidationException("Çalışma kaydı bulunamadı.");
        if(entry.RecordedByUserId!=actor) throw new UnauthorizedAccessException("Yalnızca kendi kaydettiğiniz çalışma süresini düzeltebilirsiniz.");
        entry.Minutes=checked((int)Math.Round(hours*60m,0,MidpointRounding.AwayFromZero));
        entry.UpdatedAt=DateTime.UtcNow;
        Action(orderId,actor,"Çalışma saati kaydı düzenlendi.");
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteLaborAsync(int orderId,int laborId,int actor,CancellationToken ct=default)
    {
        await WritableAsync(orderId,actor,ct);
        var entry=await _db.WorkOrderLaborEntries.SingleOrDefaultAsync(x=>x.Id==laborId && x.WorkOrderId==orderId,ct);
        if(entry==null) throw new ValidationException("Çalışma kaydı bulunamadı.");
        if(entry.RecordedByUserId!=actor) throw new UnauthorizedAccessException("Yalnızca kendi kaydettiğiniz kaydı kaldırabilirsiniz.");
        _db.WorkOrderLaborEntries.Remove(entry);
        Action(orderId,actor,"Yanlış çalışma saati kaydı kaldırıldı.");
        await _db.SaveChangesAsync(ct);
    }

    public async Task RemoveAssetAsync(int orderId,int assetId,int actor,CancellationToken ct=default)
    {
        await WritableAsync(orderId,actor,ct);
        var record=await _db.WorkOrderAssetWorks.SingleOrDefaultAsync(x=>x.WorkOrderId==orderId && x.AssetId==assetId,ct);
        if(record==null) throw new ValidationException("Bu demirbaş iş emri işlem listesinde bulunamadı.");
        _db.WorkOrderAssetWorks.Remove(record);
        Action(orderId,actor,"İşlem yapılacak demirbaş listesi güncellendi.");
        await _db.SaveChangesAsync(ct);
    }

    public async Task SaveLaborBatchAsync(LaborBatchCommand cmd,int actor,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        await WritableAsync(cmd.WorkOrderId,actor,ct);
        var chosen=(cmd.Rows??new()).Where(x=>x.Selected).ToList();
        if(chosen.Count==0) throw new ValidationException("En az bir personel seçiniz.");
        if(chosen.Select(x=>x.TeamMemberId).Distinct().Count()!=chosen.Count)
            throw new ValidationException("Aynı personel iki kere gönderilemez.");
        foreach(var row in chosen)
        {
            if(row.Hours<=0 || row.Hours>24)
                throw new ValidationException("Çalışma süresi 0 ile 24 saat arasında olmalıdır.");
        }
        var ids=chosen.Select(x=>x.TeamMemberId).ToArray();
        var count=await _db.WorkOrderPersonnels.AsNoTracking().CountAsync(x=>
            x.WorkOrderId==cmd.WorkOrderId && ids.Contains(x.TeamMemberId) && x.IsActive &&
            x.ReleasedAt==null && x.TeamMember.IsActive && x.TeamMember.LeftAt==null,ct);
        if(count!=chosen.Count) throw new ValidationException("Yalnızca aktif atanmış takım üyeleri seçilebilir.");
        await using var tx=await _db.Database.BeginTransactionAsync(ct);
        foreach(var row in chosen)
        {
            var minutes=checked((int)Math.Round(row.Hours*60m,0,MidpointRounding.AwayFromZero));
            _db.WorkOrderLaborEntries.Add(new WorkOrderLaborEntry{
                WorkOrderId=cmd.WorkOrderId,TeamMemberId=row.TeamMemberId,
                Minutes=minutes,RecordedByUserId=actor,WorkedAt=DateTime.UtcNow});
            Action(cmd.WorkOrderId,actor,$"Personel çalışma süresi kaydedildi: {minutes} dakika.");
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task SaveExplanationAsync(int workOrderId,string explanation,int actor,CancellationToken ct=default)
    {
        var order=await WritableAsync(workOrderId,actor,ct);
        explanation=(explanation??"").Trim();
        if(explanation.Length<10 || explanation.Length>2000)
            throw new ValidationException("İşlem açıklaması 10 ile 2000 karakter arasında olmalıdır.");
        order.ResultDescription=explanation;
        var diagnosis=await _db.WorkOrderDiagnoses.SingleOrDefaultAsync(x=>x.WorkOrderId==workOrderId,ct);
        if(diagnosis!=null) { diagnosis.Explanation=explanation;diagnosis.UpdatedAt=DateTime.UtcNow; }
        Action(workOrderId,actor,"Çalışma açıklaması güncellendi.");
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddAssetAsync(AssetWorkCommand cmd,int actor,CancellationToken ct=default)
    {
        Validator.ValidateObject(cmd,new ValidationContext(cmd),true);
        await WritableAsync(cmd.WorkOrderId,actor,ct);
        if(!await _db.Assets.AsNoTracking().AnyAsync(x=>x.Id==cmd.AssetId && x.Status==AssetStatusEnum.Active,ct))
            throw new ValidationException("Seçilen demirbaş bulunamadı veya aktif değil.");
        var existing=await _db.WorkOrderAssetWorks.SingleOrDefaultAsync(x=>
            x.WorkOrderId==cmd.WorkOrderId && x.AssetId==cmd.AssetId,ct);
        if(existing==null) _db.WorkOrderAssetWorks.Add(new WorkOrderAssetWork{
            WorkOrderId=cmd.WorkOrderId,AssetId=cmd.AssetId,RecordedByUserId=actor,
            Description=cmd.Description?.Trim(),WorkedAt=DateTime.UtcNow});
        else { existing.Description=cmd.Description?.Trim();existing.UpdatedAt=DateTime.UtcNow; }
        Action(cmd.WorkOrderId,actor,$"Demirbaş işlem kaydı: {cmd.AssetId}.");
        await _db.SaveChangesAsync(ct);
    }
    public async Task SaveDiagnosisAsync(DiagnosisCommand cmd,int actor,CancellationToken ct=default)
    {
        var order=await WritableAsync(cmd.WorkOrderId,actor,ct);
        // Arıza adımında açıklama girilmez; bir önceki adımda kaydedilen kullanılır.
        cmd.Explanation=order.ResultDescription??"";
        Validator.ValidateObject(cmd,new ValidationContext(cmd),true);
        var reasonOk=await _failureCatalog.IsReasonAllowedForSubTypeAsync(order.WorkSubTypeId,cmd.ReasonId,ct);
        var resultOk=await _failureCatalog.IsResultAllowedForReasonAsync(cmd.ReasonId,cmd.ResultId,ct);
        if(!reasonOk || !resultOk) throw new ValidationException("Arıza sebebi ve sonuç iş alt türüyle uyumlu değil.");
        var record=await _db.WorkOrderDiagnoses.SingleOrDefaultAsync(x=>x.WorkOrderId==cmd.WorkOrderId,ct);
        if(record==null) _db.WorkOrderDiagnoses.Add(new WorkOrderDiagnosis{
            WorkOrderId=cmd.WorkOrderId,WorkFailureReasonId=cmd.ReasonId,
            WorkResolutionResultId=cmd.ResultId,Explanation=cmd.Explanation.Trim(),RecordedByUserId=actor});
        else {record.WorkFailureReasonId=cmd.ReasonId;record.WorkResolutionResultId=cmd.ResultId;
            record.Explanation=cmd.Explanation.Trim();record.RecordedByUserId=actor;record.UpdatedAt=DateTime.UtcNow;}
        order.ResultDescription=cmd.Explanation.Trim();
        Action(cmd.WorkOrderId,actor,"Arıza sebebi, sonuç ve çalışma açıklaması kaydedildi.");
        await _db.SaveChangesAsync(ct);
    }
    // V31: Ayrılmış malzeme fiziksel stoktan hemen düşülmez.
    public async Task ReserveMaterialAsync(int id,int warehouseId,int materialId,decimal quantity,int actor,CancellationToken ct=default)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await WritableAsync(id,actor,ct);
        if(quantity<=0 || quantity>999999999m) throw new ValidationException("Malzeme miktarı geçersiz.");
        if(!await _db.WarehousePersonnels.AsNoTracking().AnyAsync(x=>x.UserId==actor && x.WarehouseId==warehouseId && x.Warehouse.IsActive && x.User.IsActive,ct))
            throw new UnauthorizedAccessException("Yalnızca görevli olduğunuz ambardan malzeme ayırabilirsiniz.");
        if(!await _db.Materials.AsNoTracking().AnyAsync(x=>x.Id==materialId && x.IsActive,ct))
            throw new ValidationException("Malzeme aktif değil.");
        // Mevcut ambar servisinin malzeme-kategori/organizasyon eşleşmesini koru.
        var permittedMaterials=await _warehouses.GetMaterialsForWarehouseAsync(warehouseId,actor,true,ct);
        if(!permittedMaterials.Any(x=>x.Id==materialId))
            throw new ValidationException("Malzeme seçilen ambar için uygun veya stokta değil.");
        var stock=await _db.WarehouseStocks.AsNoTracking()
            .Where(x=>x.WarehouseId==warehouseId && x.MaterialId==materialId)
            .Select(x=>(decimal?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0m;
        var reserved=await _db.WorkOrderMaterialReservations.AsNoTracking()
            .Where(x=>x.WarehouseId==warehouseId && x.MaterialId==materialId && x.IsActive &&
                x.WorkOrder.Status!=WorkStatusEnum.Completed && x.WorkOrder.Status!=WorkStatusEnum.Cancelled)
            .SumAsync(x=>(decimal?)x.Quantity,ct) ?? 0m;
        if(stock-reserved < quantity)
            throw new ValidationException($"Kullanılabilir stok yetersiz. Serbest miktar: {stock-reserved}.");
        var record=await _db.WorkOrderMaterialReservations.SingleOrDefaultAsync(x=>
            x.WorkOrderId==id && x.WarehouseId==warehouseId && x.MaterialId==materialId && x.IsActive,ct);
        if(record!=null){
            if(record.ReservedByUserId!=actor)throw new UnauthorizedAccessException("Bu malzeme başka personel tarafından ayrılmış; düzenleyemezsiniz.");
            record.Quantity+=quantity;
            record.UpdatedAt=DateTime.UtcNow;
        }else{
            _db.WorkOrderMaterialReservations.Add(new WorkOrderMaterialReservation{
                WorkOrderId=id,WarehouseId=warehouseId,MaterialId=materialId,Quantity=quantity,
                ReservedByUserId=actor,ReservedAt=DateTime.UtcNow,CreatedAt=DateTime.UtcNow,IsActive=true});
        }
        Action(id,actor,$"Malzeme rezervasyonu yapıldı: {quantity} birim.");
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task UpdateReservedMaterialAsync(int id,int reservationId,decimal quantity,int actor,CancellationToken ct=default)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await WritableAsync(id,actor,ct);
        if(quantity<=0)throw new ValidationException("Miktar sıfırdan büyük olmalıdır.");
        var record=await _db.WorkOrderMaterialReservations.SingleOrDefaultAsync(x=>
            x.Id==reservationId && x.WorkOrderId==id && x.IsActive,ct)
            ?? throw new ValidationException("Rezervasyon bulunamadı.");
        if(record.ReservedByUserId!=actor)throw new UnauthorizedAccessException("Bu malzeme rezervasyonunu yalnızca ekleyen personel düzenleyebilir.");
        var stock=await _db.WarehouseStocks.AsNoTracking().Where(x=>x.WarehouseId==record.WarehouseId && x.MaterialId==record.MaterialId)
            .Select(x=>(decimal?)x.Quantity).SingleOrDefaultAsync(ct) ?? 0m;
        var others=await _db.WorkOrderMaterialReservations.AsNoTracking().Where(x=>x.Id!=reservationId && x.IsActive &&
            x.WarehouseId==record.WarehouseId && x.MaterialId==record.MaterialId &&
            x.WorkOrder.Status!=WorkStatusEnum.Cancelled && x.WorkOrder.Status!=WorkStatusEnum.Completed)
            .SumAsync(x=>(decimal?)x.Quantity,ct) ?? 0m;
        if(stock-others<quantity)throw new ValidationException("Kullanılabilir stok yeni miktara yetmiyor.");
        record.Quantity=quantity;record.UpdatedAt=DateTime.UtcNow;
        Action(id,actor,$"Malzeme rezervasyon miktarı değiştirildi: {quantity}.");
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task DeleteReservedMaterialAsync(int id,int reservationId,int actor,CancellationToken ct=default)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await WritableAsync(id,actor,ct);
        var record=await _db.WorkOrderMaterialReservations.SingleOrDefaultAsync(x=>x.Id==reservationId && x.WorkOrderId==id && x.IsActive,ct)
            ?? throw new ValidationException("Rezervasyon bulunamadı.");
        if(record.ReservedByUserId!=actor)throw new UnauthorizedAccessException("Rezervasyonu yalnızca ekleyen personel kaldırabilir.");
        record.IsActive=false;record.UpdatedAt=DateTime.UtcNow;
        Action(id,actor,"Malzeme rezervasyonu kaldırıldı.");
        await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    // Geriye dönük sözleşme korunur: V31 ekranı stok düşüren bu metodu çağırmaz.
    public Task<string> UseMaterialAsync(int id,int warehouseId,int materialId,decimal quantity,int actor,CancellationToken ct=default)
        => throw new InvalidOperationException("V31'de doğrudan malzeme tüketimi kapatıldı. ReserveMaterialAsync kullanılmalıdır.");

    private async Task ChangeStateAsync(WorkOrder order,int actor,WorkStatusEnum next,string description,CancellationToken ct)
    {
        var previous=order.Status;
        order.Status=next;
        var now=DateTime.UtcNow;
        if(next==WorkStatusEnum.PendingApproval)order.SubmittedForApprovalAt=now;
        if(next==WorkStatusEnum.Completed)
        {
            order.CompletedAt=now;order.ApprovedByUserId=actor;
            if (order.PlannedMaintenanceId.HasValue)
            {
                var plan = await _db.PlannedMaintenances.SingleOrDefaultAsync(
                    x => x.Id == order.PlannedMaintenanceId.Value, ct);
                if (plan != null && (!plan.LastMaintenanceDate.HasValue || plan.LastMaintenanceDate < now))
                {
                    plan.LastMaintenanceDate = now;
                    plan.NextMaintenanceDate = MaintenanceManagement.Domain.Services.PlannedMaintenanceCalendar.Next(
                        now, plan.PeriodCount, plan.PeriodUnit);
                    plan.UpdatedAt = now;
                }
            }
        }
        if(next==WorkStatusEnum.InProgress)order.SubmittedForApprovalAt=null;
        _db.WorkOrderStatusHistories.Add(new WorkOrderStatusHistory{
            WorkOrderId=order.Id,PreviousStatus=previous,NewStatus=next,
            ChangedAt=now,ChangedByUserId=actor,Description=description});
        Action(order.Id,actor,description);
        await _db.SaveChangesAsync(ct);
    }
    public async Task SubmitAsync(int id,int actor,CancellationToken ct=default)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var order=await WritableAsync(id,actor,ct);
        if(!await _db.WorkOrderLaborEntries.AnyAsync(x=>x.WorkOrderId==id,ct))
            throw new ValidationException("En az bir personel çalışma kaydı girilmelidir.");
        if(!await _db.WorkOrderDiagnoses.AnyAsync(x=>x.WorkOrderId==id,ct))
            throw new ValidationException("Arıza sebebi, sonuç ve açıklama kaydedilmelidir.");
        await ChangeStateAsync(order,actor,WorkStatusEnum.PendingApproval,"İş emri onaya gönderildi.",ct);
        await tx.CommitAsync(ct);
    }
    public async Task ApproveAsync(int id,int actor,CancellationToken ct=default)
    {
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var order=await ChiefOrderAsync(id,actor,ct);
        if(order.Status!=WorkStatusEnum.PendingApproval)throw new InvalidOperationException("İş emri onay beklemiyor.");
        // Tek transaction: önce bu işin rezervasyonlarını serbest bırak;
        // ardından mevcut WarehouseOperationsService ile gerçek stok/hareket yaz.
        var reservations=await _db.WorkOrderMaterialReservations
            .Where(x=>x.WorkOrderId==id && x.IsActive)
            .OrderBy(x=>x.Id).ToListAsync(ct);
        foreach(var reservation in reservations){
            reservation.IsActive=false;
            reservation.UpdatedAt=DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        foreach(var reservation in reservations){
            var reference=await _warehouses.ConsumeForWorkOrderAsync(new WorkOrderMaterialUsageInput{
                WorkOrderId=id,WarehouseId=reservation.WarehouseId,MaterialId=reservation.MaterialId,
                Quantity=reservation.Quantity,Description="Şef onayıyla kesinleşen iş emri malzeme tüketimi"},
                reservation.ReservedByUserId,ct);
            Action(id,actor,"Onay sonrası stok çıkışı gerçekleştirildi. Hareket: "+reference);
        }
        await ChangeStateAsync(order,actor,WorkStatusEnum.Completed,"Şef tarafından onaylandı.",ct);
        await tx.CommitAsync(ct);
    }
    public async Task ReturnAsync(int id,int actor,string reason,CancellationToken ct=default)
    {
        if(string.IsNullOrWhiteSpace(reason) || reason.Trim().Length<5 || reason.Length>1000)
            throw new ValidationException("İade gerekçesi 5-1000 karakter olmalıdır.");
        await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var order=await ChiefOrderAsync(id,actor,ct);
        if(order.Status!=WorkStatusEnum.PendingApproval)throw new InvalidOperationException("İş emri onay beklemiyor.");
        await ChangeStateAsync(order,actor,WorkStatusEnum.InProgress,"Geri çevrildi. Gerekçe: "+reason.Trim(),ct);
        await tx.CommitAsync(ct);
    }
}
