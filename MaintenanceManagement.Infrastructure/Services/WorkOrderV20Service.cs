using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MaintenanceManagement.Application.DTOs.WorkOrderManagement;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
namespace MaintenanceManagement.Infrastructure.Services;

// İş emri organizasyonu her zaman oturumdaki kullanıcının PrimaryUnitId değeridir.
// Rol/izin tanımları tamamlanıncaya kadar yalnızca bu modülde geçici yetki modu kullanılır.
public sealed class WorkOrderV20Service : IWorkOrderV20Service {
 private readonly ApplicationDbContext _db;
 private readonly IWorkOrderNumberService _numbers;
   // GEÇİCİ: Rol ve yetki tanımları tamamlandığında true yapın.
  private readonly IHostEnvironment _host;
  private readonly IConfiguration _configuration;
  private bool EnforceRolePermissions => !WorkOrderTestMode.AssumeAdmin(_host,_configuration);
  private const string CreatePermission = "WORK_ORDER_CREATE";
  private const string ApprovePermission = "WORK_ORDER_APPROVE";
  private readonly IRoleWorkSubTypePermissionService _permissions;
  public WorkOrderV20Service(ApplicationDbContext db, IWorkOrderNumberService numbers,
      IRoleWorkSubTypePermissionService permissions, IHostEnvironment host, IConfiguration configuration)
  { _db=db; _numbers=numbers; _permissions=permissions; _host=host; _configuration=configuration; }

  private async Task<(int UnitId,string Name)> CurrentUnitAsync(int actorId,CancellationToken ct){
    var user=await _db.Users.AsNoTracking().Where(x=>x.Id==actorId&&x.IsActive&&x.HasSystemAccess)
     .Select(x=>new {x.PrimaryUnitId,Name=x.PrimaryUnit.Name}).SingleOrDefaultAsync(ct);
    if(user==null||user.PrimaryUnitId<=0)throw new UnauthorizedAccessException("Aktif kullanıcı veya ana birimi bulunamadı.");
    return (user.PrimaryUnitId,user.Name);
  }
  private Task<bool> HasPermissionAsync(int actorId,int unitId,int subTypeId,string code,CancellationToken ct)
    => !EnforceRolePermissions ? Task.FromResult(true)
       : _permissions.HasUserActivePermissionAsync(actorId,unitId,subTypeId,code,ct);
  private async Task EnsureCreatePermissionAsync(int actorId,int unitId,int subTypeId,CancellationToken ct){
    if(!await HasPermissionAsync(actorId,unitId,subTypeId,CreatePermission,ct))
      throw new UnauthorizedAccessException("Bu iş alt türünde kendi biriminize iş emri oluşturma yetkiniz bulunmuyor.");
  }
  private async Task<int[]> GetAllowedSubtypesAsync(int actorId,int unitId,CancellationToken ct){
    var candidates=await _db.WorkSubTypeUnitRoutes.AsNoTracking()
      .Where(x=>x.UnitId==unitId&&x.IsActive&&x.WorkSubType.IsActive)
      .Select(x=>x.WorkSubTypeId).Distinct().ToListAsync(ct);
    var result=new List<int>();
    foreach(var id in candidates)
      if(await HasPermissionAsync(actorId,unitId,id,CreatePermission,ct))result.Add(id);
    return result.ToArray();
  }
  private async Task EnsureAnyCreatePermissionAsync(int actorId,int unitId,CancellationToken ct){
    if((await GetAllowedSubtypesAsync(actorId,unitId,ct)).Length==0)
      throw new UnauthorizedAccessException("Biriminizde iş emri oluşturma yetkiniz olan aktif iş alt türü bulunamadı.");
  }
 public async Task<WorkOrderCreateV20Options> GetCreateOptionsAsync(int actorId,CancellationToken ct=default){
  var (unitId,unitName)=await CurrentUnitAsync(actorId,ct);
  await EnsureAnyCreatePermissionAsync(actorId,unitId,ct);
  var typeIds=await _db.UnitWorkTypes.AsNoTracking().Where(x=>x.UnitId==unitId&&x.IsActive&&x.WorkType.IsActive).Select(x=>x.WorkTypeId).ToListAsync(ct);
  var subtypeIds=await GetAllowedSubtypesAsync(actorId,unitId,ct);
  return new WorkOrderCreateV20Options {
   UnitId=unitId, UnitName=unitName,
   Types=await _db.WorkTypes.AsNoTracking().Where(x=>typeIds.Contains(x.Id)).OrderBy(x=>x.Name).Select(x=>new WorkOrderCreateV20Option{Id=x.Id,Name=x.Name}).ToListAsync(ct),
   SubTypes=await _db.WorkSubTypes.AsNoTracking().Where(x=>subtypeIds.Contains(x.Id)&&typeIds.Contains(x.WorkTypeId)).OrderBy(x=>x.Name).Select(x=>new WorkOrderCreateV20Option{Id=x.Id,ParentId=x.WorkTypeId,Name=x.Name}).ToListAsync(ct),
   Assets=await _db.Assets.AsNoTracking().OrderBy(x=>x.Name)
    .Select(x=>new WorkOrderCreateV20Option{
       Id=x.Id, Name=x.Name, ParentId=x.SiteLocationId??0,
       Barcode=x.BarcodeNumber
    }).ToListAsync(ct),
   Locations=await _db.SiteLocations.AsNoTracking().OrderBy(x=>x.Name)
    .Select(x=>new WorkOrderCreateV20Option{
      Id=x.Id, Name=x.Name, Latitude=Convert.ToDecimal(x.Latitude), Longitude=Convert.ToDecimal(x.Longitude)
    }).ToListAsync(ct),
   Teams=await _db.Teams.AsNoTracking().Where(x=>x.UnitId==unitId&&x.IsActive).OrderBy(x=>x.Name).Select(x=>new WorkOrderCreateV20Option{Id=x.Id,Name=x.Name}).ToListAsync(ct)
  };
 }
 public async Task<IReadOnlyList<WorkOrderCreateV20Option>> GetAssignmentTeamsAsync(
    int actorId, int orderId, CancellationToken ct=default)
 {
    var (unitId,_) = await CurrentUnitAsync(actorId,ct);
    var source = await _db.WorkOrders.AsNoTracking()
        .Where(x => x.Id == orderId && x.ResponsibleUnitId == unitId && x.PlannedMaintenanceId != null &&
            x.TeamId == null && x.Status == WorkStatusEnum.New)
        .Select(x => (int?)x.WorkSubTypeId).FirstOrDefaultAsync(ct);
    if (!source.HasValue) return Array.Empty<WorkOrderCreateV20Option>();
    await EnsureCreatePermissionAsync(actorId,unitId,source.Value,ct);
    return await _db.Teams.AsNoTracking().Where(x => x.UnitId == unitId && x.IsActive)
        .OrderBy(x => x.Name).Select(x => new WorkOrderCreateV20Option{Id=x.Id,Name=x.Name})
        .ToListAsync(ct);
 }

 public async Task AssignPoolOrderAsync(int actorId,int orderId,int teamId,
     IReadOnlyList<int> userIds,CancellationToken ct=default)
 {
    var (unitId,_) = await CurrentUnitAsync(actorId,ct);
    var ids = (userIds ?? Array.Empty<int>()).Distinct().ToArray();
    if(teamId<=0 || ids.Length<1 || ids.Length>100 || ids.Any(x=>x<=0))
       throw new ValidationException("Takım ve en az bir aktif personel seçiniz.");
    await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
    var order = await _db.WorkOrders.SingleOrDefaultAsync(x=>x.Id==orderId,ct)
        ?? throw new ValidationException("İş emri bulunamadı.");
    if(order.ResponsibleUnitId!=unitId || !order.PlannedMaintenanceId.HasValue ||
        order.TeamId.HasValue || order.Status!=WorkStatusEnum.New)
       throw new ValidationException("Yalnızca kendi biriminizde atanmamış yeni planlı bakım işi atanabilir.");
    await EnsureCreatePermissionAsync(actorId,unitId,order.WorkSubTypeId,ct);
    if(!await _db.Teams.AsNoTracking().AnyAsync(t=>t.Id==teamId && t.UnitId==unitId && t.IsActive,ct))
       throw new ValidationException("Takım biriminize bağlı veya aktif değil.");
    var memberIds=await _db.TeamMembers.AsNoTracking()
       .Where(m=>m.TeamId==teamId && m.IsActive && m.LeftAt==null && ids.Contains(m.UserId)
           && m.User.IsActive && m.User.HasSystemAccess)
       .Select(m=>m.Id).ToArrayAsync(ct);
    if(memberIds.Length!=ids.Length)throw new ValidationException("Seçilen personeller aktif takım üyeleri değil.");
    var now=DateTime.UtcNow;
    order.TeamId=teamId;
    foreach(var memberId in memberIds)
       _db.WorkOrderPersonnels.Add(new WorkOrderPersonnel{
           WorkOrderId=order.Id,TeamMemberId=memberId,AssignedByUserId=actorId,
           AssignedAt=now,IsActive=true });
    _db.WorkOrderActions.Add(new WorkOrderAction{
        WorkOrderId=order.Id,PerformedByUserId=actorId,PerformedAt=now,
        Description="Planlı bakım iş emri birim havuzundan takıma ve personele atandı." });
    await _db.SaveChangesAsync(ct);
    await tx.CommitAsync(ct);
 }

 public async Task<IReadOnlyList<WorkOrderPersonOption>> CreateTeamMembersAsync(int actorId,int teamId,CancellationToken ct=default){
  var (unitId,_)=await CurrentUnitAsync(actorId,ct);await EnsureAnyCreatePermissionAsync(actorId,unitId,ct);
  if(!await _db.Teams.AsNoTracking().AnyAsync(x=>x.Id==teamId&&x.UnitId==unitId&&x.IsActive,ct))throw new ValidationException("Bu takım biriminize ait değil.");
  return await _db.TeamMembers.AsNoTracking().Where(x=>x.TeamId==teamId&&x.IsActive&&x.LeftAt==null&&x.User.IsActive&&x.User.HasSystemAccess)
   .OrderBy(x=>x.User.FirstName).Select(x=>new WorkOrderPersonOption{UserId=x.UserId,Name=x.User.FirstName+" "+x.User.LastName,Assigned=false}).ToListAsync(ct);
 }
 public async Task<int> CreateAsync(int actorId,WorkOrderCreateV20Command dto,CancellationToken ct=default){
  ArgumentNullException.ThrowIfNull(dto);
  Validator.ValidateObject(dto,new ValidationContext(dto),true);
  var (unitId,_)=await CurrentUnitAsync(actorId,ct);
  await EnsureCreatePermissionAsync(actorId,unitId,dto.WorkSubTypeId,ct);
  // Kullanıcıdan öncelik alınmaz; sunucu Normal değerini uygular.
  if(!await _db.UnitWorkTypes.AsNoTracking().AnyAsync(x=>x.UnitId==unitId&&x.WorkTypeId==dto.WorkTypeId&&x.IsActive,ct)
     || !await _db.WorkSubTypeUnitRoutes.AsNoTracking().AnyAsync(x=>x.UnitId==unitId&&x.WorkSubTypeId==dto.WorkSubTypeId&&x.IsActive,ct)
     || !await _db.WorkSubTypes.AsNoTracking().AnyAsync(x=>x.Id==dto.WorkSubTypeId&&x.WorkTypeId==dto.WorkTypeId&&x.IsActive,ct))
      throw new ValidationException("İş türü/alt türü organizasyonunuza bağlı değil.");
  // Başlık zorunlu alan olduğundan seçilen aktif iş alt türünden üretilir.
  var generatedTitle = await _db.WorkSubTypes.AsNoTracking()
      .Where(x=>x.Id==dto.WorkSubTypeId && x.IsActive && x.WorkTypeId==dto.WorkTypeId)
      .Select(x=>x.Name).SingleOrDefaultAsync(ct);
  if(string.IsNullOrWhiteSpace(generatedTitle))throw new ValidationException("Başlık oluşturulacak iş alt türü bulunamadı.");
  generatedTitle=generatedTitle.Trim();
  if(generatedTitle.Length>200)generatedTitle=generatedTitle[..200];
  if(dto.AssetId.HasValue&&!await _db.Assets.AsNoTracking().AnyAsync(x=>x.Id==dto.AssetId.Value,ct))throw new ValidationException("Demirbaş bulunamadı.");
  // İş emrinin konum bilgisi mevcut WorkOrder tablosunda ayrı kolon olarak yoktur.
  // V26 konumu WorkOrderAction işlem açıklamasında izlenebilir şekilde saklar.
  string? locationNote = null;
  if(dto.SiteLocationId.HasValue){
     var site=await _db.SiteLocations.AsNoTracking().Where(x=>x.Id==dto.SiteLocationId.Value)
       .Select(x=>x.Name).FirstOrDefaultAsync(ct);
     if(site==null)throw new ValidationException("Seçilen kayıtlı konum bulunamadı.");
     locationNote="Kayıtlı konum: "+site;
  }
  if(dto.Latitude.HasValue != dto.Longitude.HasValue)
     throw new ValidationException("Enlem ve boylam birlikte girilmelidir.");
  if(dto.Latitude.HasValue && (dto.Latitude.Value < -90 || dto.Latitude.Value > 90 || dto.Longitude!.Value < -180 || dto.Longitude.Value > 180))
     throw new ValidationException("Konum koordinatları geçersiz.");
  if(dto.Latitude.HasValue)
     locationNote="Harita konumu: "+dto.Latitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
       +", "+dto.Longitude!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
  if(!string.IsNullOrWhiteSpace(dto.LocationDescription))
     locationNote=string.IsNullOrWhiteSpace(locationNote)?"Konum: "+dto.LocationDescription.Trim():locationNote+" · "+dto.LocationDescription.Trim();
  if(!await _db.Teams.AsNoTracking().AnyAsync(x=>x.Id==dto.TeamId&&x.UnitId==unitId&&x.IsActive,ct))throw new ValidationException("Seçilen takım ana biriminize ait değil.");
  var ids=dto.AssignedUserIds?.Distinct().ToArray()??Array.Empty<int>();
  if(ids.Length==0||ids.Any(x=>x<=0))throw new ValidationException("En az bir aktif takım personeli seçin.");
  await using var tx=await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
  var members=await _db.TeamMembers.AsNoTracking().Where(x=>x.TeamId==dto.TeamId&&x.IsActive&&x.LeftAt==null&&ids.Contains(x.UserId)&&x.User.IsActive&&x.User.HasSystemAccess)
   .Select(x=>new{x.Id,x.UserId}).ToListAsync(ct);
  if(members.Count!=ids.Length)throw new ValidationException("Seçilen kullanıcılar aktif takım üyesi değil.");
  var now=DateTime.UtcNow;
  var order=new WorkOrder {WorkOrderNumber=await _numbers.NextAsync(ct),Title=generatedTitle,Description=dto.Description.Trim(),
   ResponsibleUnitId=unitId,TeamId=dto.TeamId,WorkSubTypeId=dto.WorkSubTypeId,AssetId=dto.AssetId,
   CreatedByUserId=actorId,Status=WorkStatusEnum.New,Priority=WorkPriorityEnum.Normal,CreatedAt=now};
  _db.WorkOrders.Add(order);await _db.SaveChangesAsync(ct);
  order.WorkOrderNumber = await _numbers.FinalizeAsync(order.Id,ct);
  _db.WorkOrderStatusHistories.Add(new WorkOrderStatusHistory{WorkOrderId=order.Id,PreviousStatus=null,NewStatus=WorkStatusEnum.New,ChangedByUserId=actorId,ChangedAt=now,Description="Doğrudan iş emri oluşturuldu."});
  _db.WorkOrderActions.Add(new WorkOrderAction{WorkOrderId=order.Id,PerformedByUserId=actorId,PerformedAt=now,Description="İş emri kendi organizasyonunda oluşturuldu." + (string.IsNullOrWhiteSpace(locationNote)?"":" Konum: "+locationNote)});
  foreach(var member in members)_db.WorkOrderPersonnels.Add(new WorkOrderPersonnel{WorkOrderId=order.Id,TeamMemberId=member.Id,AssignedByUserId=actorId,AssignedAt=now,IsActive=true});
  await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return order.Id;
 }
 public async Task<IReadOnlyList<WorkOrderSummaryRow>> FilterAsync(int actorId,WorkOrderMonitorV20Filter filter,CancellationToken ct=default){
  filter??=new();filter.Page=Math.Clamp(filter.Page,1,10000);var (unitId,_)=await CurrentUnitAsync(actorId,ct);
  filter.Scope=filter.Scope is "unit" or "children" or "created" ? filter.Scope : "assigned";
  var query=_db.WorkOrders.AsNoTracking().AsQueryable();
  if(filter.Scope=="assigned")query=query.Where(x=>x.Personnel.Any(p=>p.IsActive&&p.ReleasedAt==null&&p.TeamMember.UserId==actorId&&p.TeamMember.IsActive&&p.TeamMember.LeftAt==null));
  else if(filter.Scope=="created")query=query.Where(x=>x.CreatedByUserId==actorId);
  else {
   // Görüntüleme izni sunucuda kontrol edilir. Alt birimler yalnızca doğrudan altları değil, tüm nesli içerir.
   // Kapsamdaki her iş emri ayrıca rol–alt tür–organizasyon yetkisiyle filtrelenecek.
   if(filter.Scope=="unit")query=query.Where(x=>x.ResponsibleUnitId==unitId);
   else {
    var units=await _db.Units.AsNoTracking().Select(x=>new{x.Id,x.ParentUnitId}).ToListAsync(ct);
    var seen=new HashSet<int>{unitId};var descendants=new HashSet<int>();var pending=new Queue<int>();pending.Enqueue(unitId);
    while(pending.Count>0){var current=pending.Dequeue();foreach(var child in units.Where(x=>x.ParentUnitId==current)){if(seen.Add(child.Id)){descendants.Add(child.Id);pending.Enqueue(child.Id);}}}
    var ids=descendants.ToArray();query=query.Where(x=>ids.Contains(x.ResponsibleUnitId));
   }
  }
  if(filter.Scope=="unit" || filter.Scope=="children"){
    var pairs=await query.Select(x=>new {x.ResponsibleUnitId,x.WorkSubTypeId}).Distinct().ToListAsync(ct);
    var allowed=new List<(int UnitId,int SubTypeId)>();
    foreach(var pair in pairs)
      if(await HasPermissionAsync(actorId,pair.ResponsibleUnitId,pair.WorkSubTypeId,ApprovePermission,ct)
         || await HasPermissionAsync(actorId,pair.ResponsibleUnitId,pair.WorkSubTypeId,CreatePermission,ct))
        allowed.Add((pair.ResponsibleUnitId,pair.WorkSubTypeId));
    // Parameter expression gives precise Unit + WorkSubType permission, not just unit permission.
    var param=System.Linq.Expressions.Expression.Parameter(typeof(WorkOrder),"w");
    System.Linq.Expressions.Expression predicate=System.Linq.Expressions.Expression.Constant(false);
    foreach(var pair in allowed){
      var unitTest=System.Linq.Expressions.Expression.Equal(System.Linq.Expressions.Expression.Property(param,nameof(WorkOrder.ResponsibleUnitId)),System.Linq.Expressions.Expression.Constant(pair.UnitId));
      var subtypeTest=System.Linq.Expressions.Expression.Equal(System.Linq.Expressions.Expression.Property(param,nameof(WorkOrder.WorkSubTypeId)),System.Linq.Expressions.Expression.Constant(pair.SubTypeId));
      predicate=System.Linq.Expressions.Expression.OrElse(predicate,System.Linq.Expressions.Expression.AndAlso(unitTest,subtypeTest));
    }
    query=query.Where(System.Linq.Expressions.Expression.Lambda<Func<WorkOrder,bool>>(predicate,param));
  }
  if(!string.IsNullOrWhiteSpace(filter.Search)) {var term=filter.Search.Trim();if(term.Length>100)term=term[..100];query=query.Where(x=>x.WorkOrderNumber.Contains(term)||x.Title.Contains(term));}
  if(Enum.TryParse<WorkStatusEnum>(filter.Status,true,out var status)&&Enum.IsDefined(typeof(WorkStatusEnum),status))query=query.Where(x=>x.Status==status);
  const int pageSize = 50;
  var rows=await query.OrderByDescending(x=>x.Id).Skip((filter.Page-1)*pageSize).Take(pageSize+1).Select(x=>new WorkOrderSummaryRow{
    Id=x.Id,Number=x.WorkOrderNumber,Title=x.Title,Unit=x.ResponsibleUnit.Name,Team=x.Team == null ? "Birim havuzunda" : x.Team.Name,SubType=x.WorkSubType.Name,Status=x.Status,CreatedAt=x.CreatedAt,Personnel="", IsPlannedMaintenance=x.PlannedMaintenanceId.HasValue, AssetName=x.Asset==null?null:x.Asset.Name, AssetBarcode=x.Asset==null?null:x.Asset.BarcodeNumber
   }).ToListAsync(ct);
  filter.HasNext=rows.Count>pageSize;
  if(filter.HasNext)rows.RemoveAt(rows.Count-1);
  var rowIds=rows.Select(x=>x.Id).ToArray();
  var people=await _db.WorkOrderPersonnels.AsNoTracking().Where(p=>rowIds.Contains(p.WorkOrderId)&&p.IsActive&&p.ReleasedAt==null)
   .Select(p=>new {p.WorkOrderId,Name=p.TeamMember.User.FirstName+" "+p.TeamMember.User.LastName}).ToListAsync(ct);
  foreach(var row in rows) {
    row.Personnel=string.Join(", ",people.Where(p=>p.WorkOrderId==row.Id).Select(p=>p.Name));
    row.HasAssignment=people.Any(p=>p.WorkOrderId==row.Id);
  }
  return rows;
 }

 public async Task<WorkOrderV21Detail?> DetailsAsync(int actorId,int id,CancellationToken ct=default){
   if(id<=0)return null;
   var (unitId,_)=await CurrentUnitAsync(actorId,ct);
   var order=await _db.WorkOrders.AsNoTracking()
     .Where(x=>x.Id==id)
     .Select(x=>new {
       x.Id,x.WorkOrderNumber,x.Title,x.Description,x.Status,x.CreatedAt,x.ResponsibleUnitId,x.WorkSubTypeId,
       x.CreatedByUserId,x.WorkRequestId,x.PlannedMaintenanceId,RequesterId=x.WorkRequest==null?(int?)null:x.WorkRequest.RequestedByUserId,WorkRequestNumber=x.WorkRequest==null?null:x.WorkRequest.RequestNumber,
       UnitName=x.ResponsibleUnit.Name,TeamName=x.Team == null ? "Birim havuzunda" : x.Team.Name,SubTypeName=x.WorkSubType.Name,
       WorkTypeName=x.WorkSubType.WorkType.Name,
       AssetName=x.Asset==null?null:x.Asset.Name,
       DirectAssetBarcode=x.Asset==null?null:x.Asset.BarcodeNumber,
       SourceUnitName=x.WorkRequest==null?null:x.WorkRequest.RequesterUnit.Name,
       SourceRequesterName=x.WorkRequest==null?null:(x.WorkRequest.RequestedByUser.FirstName+" "+x.WorkRequest.RequestedByUser.LastName),
       SourceDescription=x.WorkRequest==null?null:x.WorkRequest.Description,
       SourceLocationName=x.WorkRequest==null?null:x.WorkRequest.SiteLocation==null
           ?null:x.WorkRequest.SiteLocation.Name,
       SourceLocationDetail=x.WorkRequest==null?null:x.WorkRequest.LocationDescription,
       SourceAssetName=x.WorkRequest==null?null:x.WorkRequest.Asset==null?null:x.WorkRequest.Asset.Name,
       SourceAssetBarcode=x.WorkRequest==null?null:x.WorkRequest.Asset==null?null:x.WorkRequest.Asset.BarcodeNumber
     }).SingleOrDefaultAsync(ct);
   if(order==null)return null;
   var members=await _db.WorkOrderPersonnels.AsNoTracking()
     .Where(p=>p.WorkOrderId==id&&p.IsActive&&p.ReleasedAt==null&&p.TeamMember.IsActive
       &&p.TeamMember.LeftAt==null&&p.TeamMember.User.IsActive&&p.TeamMember.Team.IsActive)
     .Select(p=>new {p.TeamMember.UserId,Name=p.TeamMember.User.FirstName+" "+p.TeamMember.User.LastName})
     .ToListAsync(ct);
   var isAssigned=members.Any(x=>x.UserId==actorId);
   // Geçici modda sadece kişinin kendi birimindeki emirlerin yönetim görünümü açılır.
   // Yetki tanımlandığında rol + organizasyon + iş alt türü kontrollerine dönülür.
   var canManage = order.ResponsibleUnitId == unitId &&
       (await HasPermissionAsync(actorId,order.ResponsibleUnitId,order.WorkSubTypeId,ApprovePermission,ct)
        || await HasPermissionAsync(actorId,order.ResponsibleUnitId,order.WorkSubTypeId,CreatePermission,ct));
   // Alt birim kapsamı: yalnızca hiyerarşideki alt birim emirlerinin görüntülenmesi.
   var canViewChildUnit = false;
   if (order.ResponsibleUnitId != unitId)
   {
       var unitLinks = await _db.Units.AsNoTracking()
           .Select(u => new { u.Id, u.ParentUnitId }).ToListAsync(ct);
       var visited = new HashSet<int> { unitId };
       var pending = new Queue<int>();
       pending.Enqueue(unitId);
       while (pending.Count > 0)
       {
           var parent = pending.Dequeue();
           foreach (var child in unitLinks.Where(u => u.ParentUnitId == parent))
               if (visited.Add(child.Id))
               {
                   if (child.Id == order.ResponsibleUnitId) canViewChildUnit = true;
                   pending.Enqueue(child.Id);
               }
       }
   }
   if(EnforceRolePermissions && !isAssigned && order.CreatedByUserId!=actorId && order.RequesterId!=actorId && !canManage && !canViewChildUnit)
      throw new UnauthorizedAccessException("Bu iş emrini görüntüleme yetkiniz bulunmuyor.");
   var unified = await new UnifiedWorkTimelineReader(_db)
       .ReadAsync(order.WorkRequestId, id, ct);
   var history = unified.Select(e => new WorkOrderV21TimelineRow
   {
       Date = e.Date, Title = e.Title, Description = e.Description
   }).ToList();
   var creatorName = await _db.Users.AsNoTracking()
       .Where(u=>u.Id==order.CreatedByUserId)
       .Select(u=>u.FirstName+" "+u.LastName)
       .SingleOrDefaultAsync(ct);
   return new WorkOrderV21Detail {
      Id=order.Id,Number=order.WorkOrderNumber,Title=order.Title,Description=order.Description??"",
      WorkTypeName=order.WorkTypeName,
      SourceUnitName=order.SourceUnitName,
      SourceRequesterName=order.SourceRequesterName,
      SourceDescription=order.SourceDescription,
      SourceLocationName=string.Join(" / ",new[]{order.SourceLocationName,order.SourceLocationDetail}
          .Where(s=>!string.IsNullOrWhiteSpace(s))),
      SourceAssetName=order.SourceAssetName??order.AssetName,
      SourceAssetBarcode=order.SourceAssetBarcode??order.DirectAssetBarcode,
      CreatorName=creatorName,
      UnitName=order.UnitName,TeamName=order.TeamName,SubTypeName=order.SubTypeName,AssetName=order.AssetName,
      Personnel=string.Join(", ",members.Select(x=>x.Name)),CreatedAt=order.CreatedAt,Status=order.Status,
      HasAssignment=members.Count>0,CanStart=isAssigned && order.Status==WorkStatusEnum.New,
      CanManage=canManage,PlannedMaintenanceId=order.PlannedMaintenanceId,WorkRequestId=order.WorkRequestId,WorkRequestNumber=order.WorkRequestNumber,
      Timeline=history.OrderBy(x=>x.Date).ToList()
   };
 }
}
