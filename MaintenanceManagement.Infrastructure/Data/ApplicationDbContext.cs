using MaintenanceManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace MaintenanceManagement.Infrastructure.Data
{
    public class ApplicationDbContext : DbContext
    {
        #region Constructor

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        #endregion


        #region Organizasyon, Kullanıcı, Rol ve Yetki Yönetimi



        public DbSet<Unit> Units
        { get; set; } = null!;

        public DbSet<User> Users
        { get; set; } = null!;

        public DbSet<Role> Roles
        { get; set; } = null!;

        public DbSet<Permission> Permissions
        { get; set; } = null!;

        public DbSet<RolePermission> RolePermissions
        { get; set; } = null!;

        public DbSet<RoleWorkSubTypePermission> RoleWorkSubTypePermissions
        { get; set; } = null!;

        public DbSet<UserUnitRole> UserUnitRoles
        { get; set; } = null!;

        public DbSet<Team> Teams
        { get; set; } = null!;

        public DbSet<TeamMember> TeamMembers
        { get; set; } = null!;

        #endregion


        #region Demirbaş Yönetimi

        public DbSet<Brand> Brands
        { get; set; } = null!;

        public DbSet<AssetModel> AssetModels
        { get; set; } = null!;

        public DbSet<AssetCategory> AssetCategories
        { get; set; } = null!;

        // Demirbaş kategori - organizasyon kullanım kapsamı
        public DbSet<AssetCategoryUnit> AssetCategoryUnits
        { get; set; } = null!;

        public DbSet<AssetKind> AssetKinds
        { get; set; } = null!;

        public DbSet<Asset> Assets
        { get; set; } = null!;

        public DbSet<AssetUser> AssetUsers
        { get; set; } = null!;

        public DbSet<AssetMovement> AssetMovements
        { get; set; } = null!;

        #endregion

        #region Demirbaş Konum Yönetimi (Bina / Kat / Oda)

        public DbSet<AssetBuilding> AssetBuildings
        { get; set; } = null!;

        public DbSet<AssetBuildingFloor> AssetBuildingFloors
        { get; set; } = null!;

        public DbSet<AssetBuildingRoom> AssetBuildingRooms
        { get; set; } = null!;

        #endregion

        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

        #region İş Türü ve İş Talebi Yönetimi

        public DbSet<WorkType> WorkTypes
        { get; set; } = null!;

        public DbSet<UnitWorkType> UnitWorkTypes
        { get; set; } = null!;

        public DbSet<WorkSubType> WorkSubTypes
        { get; set; } = null!;

        // V5.1/V5.2: Rol ile iş alt türü ilişkisi (işlem izninden bağımsız).
        public DbSet<WorkSubTypeRoleAssignment> WorkSubTypeRoleAssignments
        { get; set; } = null!;

        // V7: İş alt türü için rol kapsamı (1=Talep, 2=İş Emri Yürütme).
        // Mevcut WorkSubTypeRoleAssignment kayıtları korunur.
        public DbSet<WorkSubTypeRoleScope> WorkSubTypeRoleScopes
        { get; set; } = null!;

        // V10: İş alt türlerinin farklı iş türlerinde tekrar kullanılabilmesi.
        // WorkSubType.WorkTypeId ana ilişkisi değiştirilmez.
        public DbSet<WorkTypeSubTypeLink> WorkTypeSubTypeLinks
        { get; set; } = null!;

        #region İş Emri Parametre Yönetimi

        // İş alt türü - organizasyon eşleştirmeleri ve varsayılan talep yönü.
        public DbSet<WorkSubTypeUnitRoute> WorkSubTypeUnitRoutes
        { get; set; } = null!;

        // İş alt türüne göre arıza sebebi parametreleri.
        public DbSet<WorkFailureReason> WorkFailureReasons
        { get; set; } = null!;

        // Arıza sebebine bağlı sonuç parametreleri.
        public DbSet<WorkResolutionResult> WorkResolutionResults
        { get; set; } = null!;

        // V9: Mevcut arıza sebeplerinin birden fazla iş alt türünde kullanılması.
        public DbSet<WorkSubTypeFailureReasonLink> WorkSubTypeFailureReasonLinks
        { get; set; } = null!;

        // V9: Mevcut arıza sonuçlarının birden fazla arıza sebebinde kullanılması.
        public DbSet<WorkFailureReasonResultLink> WorkFailureReasonResultLinks
        { get; set; } = null!;

        #endregion

        public DbSet<SiteLocation> SiteLocations
        { get; set; } = null!;

        public DbSet<WorkRequestGeoPoint> WorkRequestGeoPoints { get; set; } = null!;

        public DbSet<WorkRequest> WorkRequests
        { get; set; } = null!;

        public DbSet<WorkRequestFile> WorkRequestFiles
        { get; set; } = null!;

        public DbSet<WorkRequestAction> WorkRequestActions
        { get; set; } = null!;

        #endregion


        #region İş Emri ve Bakım Yönetimi

        public DbSet<WorkOrder> WorkOrders
        { get; set; } = null!;

        public DbSet<WorkOrderPersonnel> WorkOrderPersonnels
        { get; set; } = null!;

        public DbSet<WorkOrderAction> WorkOrderActions
        { get; set; } = null!;

        public DbSet<WorkOrderStatusHistory> WorkOrderStatusHistories
        { get; set; } = null!;

        public DbSet<WorkOrderFile> WorkOrderFiles
        { get; set; } = null!;

        public DbSet<PlannedMaintenance> PlannedMaintenances
        { get; set; } = null!;

        public DbSet<PlannedMaintenanceDispatch> PlannedMaintenanceDispatches
        { get; set; } = null!;

        public DbSet<MaintenanceChecklist> MaintenanceChecklists
        { get; set; } = null!;

        public DbSet<WorkOrderChecklistResult> WorkOrderChecklistResults
        { get; set; } = null!;

        public DbSet<WorkOrderMaterial> WorkOrderMaterials
        { get; set; } = null!;

        // V28: İş emri gerçekleştirme ilişki kayıtları.
        public DbSet<WorkOrderMaterialReservation> WorkOrderMaterialReservations { get; set; } = null!;
        public DbSet<WorkOrderLaborEntry> WorkOrderLaborEntries { get; set; } = null!;
        public DbSet<WorkOrderAssetWork> WorkOrderAssetWorks { get; set; } = null!;
        public DbSet<WorkOrderDiagnosis> WorkOrderDiagnoses { get; set; } = null!;

        #endregion


        #region Malzeme, Ambar ve Stok Yönetimi

        public DbSet<MeasurementUnit> MeasurementUnits
        { get; set; } = null!;

        public DbSet<MaterialCategory> MaterialCategories
        { get; set; } = null!;

        public DbSet<Material> Materials
        { get; set; } = null!;

        public DbSet<Warehouse> Warehouses
        { get; set; } = null!;

        public DbSet<WarehouseStock> WarehouseStocks
        { get; set; } = null!;

        public DbSet<StockMovement> StockMovements
        { get; set; } = null!;

        #endregion

        public DbSet<UnitCodeCounter> UnitCodeCounters { get; set; }

        public DbSet<MaterialCategoryUnit> MaterialCategoryUnits { get; set; }

        public DbSet<WarehousePersonnel> WarehousePersonnels { get; set; } = null!;


        #region Demirbaş Tür-Marka ve Üst Varlık Bağlantıları

        public DbSet<AssetKindBrand> AssetKindBrands { get; set; } = null!;
        public DbSet<AssetParentLink> AssetParentLinks { get; set; } = null!;

        #endregion

        // Demirbaşın zimmet ve iş emri DIŞINDAKİ değişiklik geçmişi.
        public DbSet<AssetAuditEvent> AssetAuditEvents { get; set; } = null!;

        #region OnModelCreating

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);


            #region Unit Fluent API

            modelBuilder.Entity<Unit>(entity =>
            {
                // =====================================
                // 1. ORGANİZASYON TÜRÜ (ENUM)
                // =====================================

                // OrganizationType entity / foreign key kullanılmaz.
                // Enum, Units tablosunda int olarak saklanır.
                entity.Property(x => x.OrganizationTypeEnum)
                    .HasConversion<int>()
                    .IsRequired();

                // =====================================
                // 2. ÜST BİRİM - ALT BİRİM
                // =====================================

                entity.HasOne(x => x.ParentUnit)
                    .WithMany(x => x.ChildUnits)
                    .HasForeignKey(x => x.ParentUnitId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region User Fluent API

            modelBuilder.Entity<User>(entity =>
            {
                // =====================================
                // 1. KULLANICININ ANA BİRİMİ
                // =====================================

                entity.HasOne(x => x.PrimaryUnit)
                    .WithMany(x => x.Users)
                    .HasForeignKey(x => x.PrimaryUnitId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region AssetCategoryUnit Fluent API

            // Mevcut AssetCategory ve Unit kayıtlarına bağlanır.
            // AssetCategoryUnit entity'sinde Id bulunmadığı için
            // AssetCategoryId + UnitId birlikte birincil anahtardır.
            modelBuilder.Entity<AssetCategoryUnit>(entity =>
            {
                entity.ToTable("AssetCategoryUnits");

                entity.HasKey(x => new
                {
                    x.AssetCategoryId,
                    x.UnitId
                });

                entity.HasOne<AssetCategory>()
                    .WithMany()
                    .HasForeignKey(x => x.AssetCategoryId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Unit>()
                    .WithMany()
                    .HasForeignKey(x => x.UnitId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region AssetMovement Fluent API

            modelBuilder.Entity<AssetMovement>(entity =>
            {
                // =====================================
                // 1. DEMİRBAŞIN ÇIKTIĞI BİRİM
                // =====================================

                entity.HasOne(x => x.FromUnit)
                    .WithMany(x => x.OutgoingAssetMovements)
                    .HasForeignKey(x => x.FromUnitId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. DEMİRBAŞIN GİTTİĞİ BİRİM
                // =====================================

                entity.HasOne(x => x.ToUnit)
                    .WithMany(x => x.IncomingAssetMovements)
                    .HasForeignKey(x => x.ToUnitId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 3. DEMİRBAŞIN ÇIKTIĞI KULLANICI
                // =====================================

                entity.HasOne(x => x.FromUser)
                    .WithMany(x => x.OutgoingUserAssetMovements)
                    .HasForeignKey(x => x.FromUserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 4. DEMİRBAŞIN GİTTİĞİ KULLANICI
                // =====================================

                entity.HasOne(x => x.ToUser)
                    .WithMany(x => x.IncomingUserAssetMovements)
                    .HasForeignKey(x => x.ToUserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 5. HAREKETİ YAPAN KULLANICI
                // =====================================

                entity.HasOne(x => x.PerformedByUser)
                    .WithMany(x => x.AssetMovementsPerformed)
                    .HasForeignKey(x => x.PerformedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region AssetUser Fluent API

            modelBuilder.Entity<AssetUser>(entity =>
            {
                // =====================================
                // 1. DEMİRBAŞIN ZİMMETLENDİĞİ KULLANICI
                // =====================================

                entity.HasOne(x => x.User)
                    .WithMany(x => x.AssetAssignments)
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. ZİMMET İŞLEMİNİ YAPAN KULLANICI
                // =====================================

                entity.HasOne(x => x.AssignedByUser)
                    .WithMany(x => x.AssignmentsMade)
                    .HasForeignKey(x => x.AssignedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkRequest Fluent API

            modelBuilder.Entity<WorkRequest>(entity =>
            {
                // =====================================
                // 1. TALEBİ OLUŞTURAN BİRİM
                // =====================================

                entity.HasOne(x => x.RequesterUnit)
                    .WithMany(x => x.RequestedWorkRequests)
                    .HasForeignKey(x => x.RequesterUnitId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. TALEPTEN SORUMLU BİRİM
                // =====================================

                entity.HasOne(x => x.ResponsibleUnit)
                    .WithMany(x => x.ResponsibleWorkRequests)
                    .HasForeignKey(x => x.ResponsibleUnitId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 3. TALEBİ OLUŞTURAN KULLANICI
                // =====================================

                entity.HasOne(x => x.RequestedByUser)
                    .WithMany(x => x.CreatedWorkRequests)
                    .HasForeignKey(x => x.RequestedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 4. TALEBİ YÖNETEN KULLANICI
                // =====================================

                entity.HasOne(x => x.ManagerUser)
                    .WithMany(x => x.ManagedWorkRequests)
                    .HasForeignKey(x => x.ManagerUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            // Serbest seçilen harita koordinatları, mevcut SiteLocation kayıtlarından ayrıdır.
            modelBuilder.Entity<WorkRequestGeoPoint>(entity =>
            {
                entity.ToTable("WorkRequestGeoPoints");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Latitude).HasPrecision(10, 7);
                entity.Property(x => x.Longitude).HasPrecision(10, 7);
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.HasIndex(x => x.WorkRequestId).IsUnique();
                entity.HasOne(x => x.WorkRequest)
                    .WithMany()
                    .HasForeignKey(x => x.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #region WorkRequestAction Fluent API

            modelBuilder.Entity<WorkRequestAction>(entity =>
            {
                // =====================================
                // 1. İŞ TALEBİ
                // =====================================

                entity.HasOne(x => x.WorkRequest)
                    .WithMany(x => x.Actions)
                    .HasForeignKey(x => x.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. İŞLEMİ GERÇEKLEŞTİREN KULLANICI
                // =====================================

                entity.HasOne(x => x.PerformedByUser)
                    .WithMany(x => x.WorkRequestActions)
                    .HasForeignKey(x => x.PerformedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkRequestFile Fluent API

            modelBuilder.Entity<WorkRequestFile>(entity =>
            {
                // =====================================
                // 1. İŞ TALEBİ
                // =====================================

                entity.HasOne(x => x.WorkRequest)
                    .WithMany(x => x.Files)
                    .HasForeignKey(x => x.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. DOSYAYI YÜKLEYEN KULLANICI
                // =====================================

                entity.HasOne(x => x.UploadedByUser)
                    .WithMany(x => x.UploadedRequestFiles)
                    .HasForeignKey(x => x.UploadedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            // V37: Planlı bakım gün/ay/yıl takvimleri ve tekil otomatik dağıtımlar.
            modelBuilder.Entity<Asset>().HasIndex(x => new { x.UnitId, x.Name })
                .HasDatabaseName("IX_Assets_UnitId_Name_Bakim");
            modelBuilder.Entity<PlannedMaintenance>(e =>
            {
                e.Property(x => x.PeriodUnit).HasMaxLength(8).IsRequired().HasDefaultValue("Day");
                e.HasIndex(x => new { x.UnitId, x.IsActive, x.NextMaintenanceDate });
                e.HasIndex(x => new { x.AssetId, x.WorkSubTypeId, x.IsActive });
            });
            modelBuilder.Entity<PlannedMaintenanceDispatch>(e =>
            {
                e.ToTable("PlannedMaintenanceDispatches");
                e.HasKey(x => x.Id);
                e.HasIndex(x => new { x.PlannedMaintenanceId, x.ScheduledForUtc }).IsUnique();
                e.HasIndex(x => x.WorkOrderId).IsUnique();
                e.HasOne(x => x.PlannedMaintenance).WithMany()
                    .HasForeignKey(x => x.PlannedMaintenanceId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.WorkOrder).WithMany()
                    .HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<WorkOrder>()
                .HasOne(x => x.Team).WithMany(x => x.WorkOrders)
                .HasForeignKey(x => x.TeamId).IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            #region WorkOrder Fluent API

            modelBuilder.Entity<WorkOrder>(entity =>
            {
                // =====================================
                // 1. İŞ EMRİNDEN SORUMLU BİRİM
                // =====================================

                entity.HasOne(x => x.ResponsibleUnit)
                    .WithMany(x => x.WorkOrders)
                    .HasForeignKey(x => x.ResponsibleUnitId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. İŞ EMRİNİ OLUŞTURAN KULLANICI
                // =====================================

                entity.HasOne(x => x.CreatedByUser)
                    .WithMany(x => x.CreatedWorkOrders)
                    .HasForeignKey(x => x.CreatedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 3. İŞ EMRİNİ ONAYLAYAN KULLANICI
                // =====================================

                entity.HasOne(x => x.ApprovedByUser)
                    .WithMany(x => x.ApprovedWorkOrders)
                    .HasForeignKey(x => x.ApprovedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 4. İŞ EMRİNİN BAĞLI OLDUĞU TALEP
                // =====================================

                // DÜZELTİLDİ:
                //
                // WorkRequest.WorkOrder bir koleksiyon
                // değildir. Tek bir WorkOrder nesnesidir.
                //
                // Bu nedenle WithMany yerine
                // WithOne kullanılmalıdır.
                //
                // Foreign Key WorkOrder sınıfındadır.

                entity.HasOne(x => x.WorkRequest)
                    .WithOne(x => x.WorkOrder)
                    .HasForeignKey<WorkOrder>(
                        x => x.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkOrderPersonnel Fluent API

            modelBuilder.Entity<WorkOrderPersonnel>(entity =>
            {
                // =====================================
                // 1. İŞ EMRİ
                // =====================================

                entity.HasOne(x => x.WorkOrder)
                    .WithMany(x => x.Personnel)
                    .HasForeignKey(x => x.WorkOrderId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. PERSONELİ ATAYAN KULLANICI
                // =====================================

                entity.HasOne(x => x.AssignedByUser)
                    .WithMany(x => x.PersonnelAssignmentsMade)
                    .HasForeignKey(x => x.AssignedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkOrderAction Fluent API

            modelBuilder.Entity<WorkOrderAction>(entity =>
            {
                // =====================================
                // 1. İŞ EMRİ
                // =====================================

                entity.HasOne(x => x.WorkOrder)
                    .WithMany(x => x.Actions)
                    .HasForeignKey(x => x.WorkOrderId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. İŞLEMİ GERÇEKLEŞTİREN KULLANICI
                // =====================================

                entity.HasOne(x => x.PerformedByUser)
                    .WithMany(x => x.WorkOrderActions)
                    .HasForeignKey(x => x.PerformedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkOrderStatusHistory Fluent API

            modelBuilder.Entity<WorkOrderStatusHistory>(entity =>
            {
                // =====================================
                // 1. İŞ EMRİ
                // =====================================

                entity.HasOne(x => x.WorkOrder)
                    .WithMany(x => x.StatusHistory)
                    .HasForeignKey(x => x.WorkOrderId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. DURUMU DEĞİŞTİREN KULLANICI
                // =====================================

                entity.HasOne(x => x.ChangedByUser)
                    .WithMany(x => x.WorkOrderStatusChanges)
                    .HasForeignKey(x => x.ChangedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            #region WorkOrderFile Fluent API

            modelBuilder.Entity<WorkOrderFile>(entity =>
            {
                // =====================================
                // 1. İŞ EMRİ
                // =====================================

                entity.HasOne(x => x.WorkOrder)
                    .WithMany(x => x.Files)
                    .HasForeignKey(x => x.WorkOrderId)
                    .OnDelete(DeleteBehavior.Restrict);


                // =====================================
                // 2. DOSYAYI YÜKLEYEN KULLANICI
                // =====================================

                entity.HasOne(x => x.UploadedByUser)
                    .WithMany(x => x.UploadedWorkOrderFiles)
                    .HasForeignKey(x => x.UploadedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion


            modelBuilder.Entity<Warehouse>(entity =>
            {
                entity.HasIndex(x => x.Code).IsUnique();
            });

            modelBuilder.Entity<WarehousePersonnel>(entity =>
            {
                entity.HasIndex(x => new { x.WarehouseId, x.UserId }).IsUnique();
                entity.HasOne(x => x.Warehouse)
                    .WithMany(x => x.WarehousePersonnels)
                    .HasForeignKey(x => x.WarehouseId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });


            #region Decimal Precision Configurations

            // =====================================
            // 1. MALZEME - MINIMUM STOK SEVIYESI
            // =====================================

            modelBuilder.Entity<Material>()
                .Property(x => x.MinimumStockLevel)
                .HasPrecision(18, 4);


            // =====================================
            // 2. KONUM - ENLEM
            // =====================================

            modelBuilder.Entity<SiteLocation>()
                .Property(x => x.Latitude)
                .HasPrecision(10, 7);


            // =====================================
            // 3. KONUM - BOYLAM
            // =====================================

            modelBuilder.Entity<SiteLocation>()
                .Property(x => x.Longitude)
                .HasPrecision(10, 7);


            // =====================================
            // 4. STOK HAREKET MIKTARI
            // =====================================

            modelBuilder.Entity<StockMovement>()
                .Property(x => x.Quantity)
                .HasPrecision(18, 4);


            // =====================================
            // 5. AMBAR STOK MIKTARI
            // =====================================

            modelBuilder.Entity<WarehouseStock>()
                .Property(x => x.Quantity)
                .HasPrecision(18, 4);


            // =====================================
            // 6. IS EMRI MALZEME MIKTARI
            // =====================================

            modelBuilder.Entity<WorkOrderMaterial>()
                .Property(x => x.Quantity)
                .HasPrecision(18, 4);


            // =====================================
            // 7. IS EMRI MALZEME BIRIM MALIYETI
            // =====================================

            modelBuilder.Entity<WorkOrderMaterial>()
                .Property(x => x.UnitCost)
                .HasPrecision(18, 2);

            #endregion



            #region Demirbaş Konum Yönetimi Fluent API

            // Binalar: haritada işaretlenecek kayıtlı yerler.
            modelBuilder.Entity<AssetBuilding>(entity =>
            {
                entity.ToTable("AssetBuildings");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name)
                    .HasMaxLength(200)
                    .IsRequired();

                // İl / ilçe / mahalle isteğe bağlı adres filtreleri (V6.4)
                entity.Property(x => x.Province)
                    .HasMaxLength(120);

                entity.Property(x => x.District)
                    .HasMaxLength(120);

                entity.Property(x => x.Neighborhood)
                    .HasMaxLength(120);
            });

            // Her binaya birden çok kat bağlanabilir.
            modelBuilder.Entity<AssetBuildingFloor>(entity =>
            {
                entity.ToTable("AssetBuildingFloors");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.HasIndex(x => new { x.AssetBuildingId, x.Name })
                    .IsUnique();

                entity.HasOne(x => x.Building)
                    .WithMany(x => x.Floors)
                    .HasForeignKey(x => x.AssetBuildingId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Her kata birden çok oda bağlanır; oda mevcut SiteLocation'a bağlanabilir.
            modelBuilder.Entity<AssetBuildingRoom>(entity =>
            {
                entity.ToTable("AssetBuildingRooms");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.HasIndex(x => new { x.AssetBuildingFloorId, x.Name })
                    .IsUnique();

                entity.HasOne(x => x.Floor)
                    .WithMany(x => x.Rooms)
                    .HasForeignKey(x => x.AssetBuildingFloorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.SiteLocation)
                    .WithMany()
                    .HasForeignKey(x => x.SiteLocationId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region Demirbaş Tür-Marka ve Üst Varlık Fluent API

            modelBuilder.Entity<AssetKindBrand>(entity =>
            {
                entity.ToTable("AssetKindBrands");
                entity.HasKey(x => new { x.AssetKindId, x.BrandId });
                entity.HasOne<AssetKind>().WithMany()
                    .HasForeignKey(x => x.AssetKindId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Brand>().WithMany()
                    .HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AssetParentLink>(entity =>
            {
                entity.ToTable("AssetParentLinks");
                entity.HasKey(x => x.AssetId); // Bir demirbaşın yalnızca bir üst varlığı olur.
                entity.HasOne<Asset>().WithMany()
                    .HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Asset>().WithMany()
                    .HasForeignKey(x => x.ParentAssetId).OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(x => x.ParentAssetId);
                entity.ToTable(t => t.HasCheckConstraint("CK_AssetParentLinks_NotSelf", "[AssetId] <> [ParentAssetId]"));
            });

            #endregion

            #region Asset Kullanılan Organizasyon ve Oda Konumu (V7.1)

            modelBuilder.Entity<Asset>(entity =>
            {
                entity.HasOne(x => x.UsingUnit)
                    .WithMany()
                    .HasForeignKey(x => x.UsingUnitId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.SiteLocation)
                    .WithMany()
                    .HasForeignKey(x => x.SiteLocationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.BarcodeNumber)
                    .HasMaxLength(100);
            });

            #endregion

            #region AssetAuditEvent Fluent API

            modelBuilder.Entity<AssetAuditEvent>(entity =>
            {
                entity.ToTable("AssetAuditEvents");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.EventType).HasMaxLength(120).IsRequired();
                entity.Property(x => x.FieldName).HasMaxLength(80).IsRequired();
                entity.Property(x => x.OldValue).HasMaxLength(2000);
                entity.Property(x => x.NewValue).HasMaxLength(2000);
                entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
                entity.HasIndex(x => new { x.AssetId, x.OccurredAt });
                entity.HasOne(x => x.Asset)
                    .WithMany()
                    .HasForeignKey(x => x.AssetId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(x => x.PerformedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Aynı demirbaşta aynı anda yalnız bir açık zimmet olabilir.
            // Mevcut verilerde birden çok açık zimmet varsa migration öncesi düzeltin.
            modelBuilder.Entity<AssetUser>()
                .HasIndex(x => x.AssetId)
                .HasDatabaseName("UX_AssetUsers_OneOpenAssignment")
                .IsUnique()
                .HasFilter("[EndDate] IS NULL");

            #endregion

            #region İş Emri Parametre Yönetimi Fluent API

            // İş alt türü birden fazla organizasyona bağlanabilir.
            // Her alt tür için aktif varsayılan talep yönü en fazla bir olabilir.
            modelBuilder.Entity<WorkSubTypeUnitRoute>(entity =>
            {
                entity.ToTable("WorkSubTypeUnitRoutes");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkSubTypeId, x.UnitId })
                    .IsUnique();

                entity.HasIndex(x => x.WorkSubTypeId)
                    .IsUnique()
                    .HasFilter("[IsActive] = 1 AND [IsDefaultForRequests] = 1");

                entity.HasOne(x => x.WorkSubType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Unit)
                    .WithMany()
                    .HasForeignKey(x => x.UnitId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Arıza sebepleri iş alt türüne bağlıdır.
            modelBuilder.Entity<WorkFailureReason>(entity =>
            {
                entity.ToTable("WorkFailureReasons");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name).HasMaxLength(150).IsRequired();

                entity.HasIndex(x => new { x.WorkSubTypeId, x.Name })
                    .IsUnique();

                entity.HasOne(x => x.WorkSubType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // İşlem sonuçları arıza sebebine bağlıdır.
            modelBuilder.Entity<WorkResolutionResult>(entity =>
            {
                entity.ToTable("WorkResolutionResults");
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name).HasMaxLength(200).IsRequired();

                entity.HasIndex(x => new { x.WorkFailureReasonId, x.Name })
                    .IsUnique();

                entity.HasOne(x => x.FailureReason)
                    .WithMany(x => x.Results)
                    .HasForeignKey(x => x.WorkFailureReasonId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region İş Alt Türü - Rol Eşleştirme Fluent API (V5.1/V5.2)

            // Roller mevcut Role tablosundan gelir. İzinler burada tanımlanmaz.
            // Her rol, aynı iş alt türüne yalnızca bir kez bağlanabilir.
            modelBuilder.Entity<WorkSubTypeRoleAssignment>(entity =>
            {
                entity.ToTable("WorkSubTypeRoleAssignments");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkSubTypeId, x.RoleId })
                    .IsUnique();

                entity.HasOne(x => x.WorkSubType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Role)
                    .WithMany()
                    .HasForeignKey(x => x.RoleId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region İş Alt Türü - Rol Kapsamları Fluent API (V7)

            // Talep edebilen roller ile iş emri yürütebilen roller ayrı tutulur.
            // Scope: 1 = Talep oluşturma, 2 = İş emri yürütme.
            // Aynı iş alt türü + rol + kapsam için yalnızca bir kayıt bulunur.
            modelBuilder.Entity<WorkSubTypeRoleScope>(entity =>
            {
                entity.ToTable("WorkSubTypeRoleScopes");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkSubTypeId, x.RoleId, x.Scope })
                    .IsUnique();

                entity.Property(x => x.Scope)
                    .IsRequired();

                entity.HasOne(x => x.WorkSubType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Role)
                    .WithMany()
                    .HasForeignKey(x => x.RoleId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region Arıza Sebebi ve Sonucu Ortak Katalog Eşleştirmeleri (V9)

            // Mevcut WorkFailureReason ve WorkResolutionResult kayıtları korunur.
            // İki yeni ilişki tablosu üzerinden birden fazla yerde kullanılabilirler.
            modelBuilder.Entity<WorkSubTypeFailureReasonLink>(entity =>
            {
                entity.ToTable("WorkSubTypeFailureReasonLinks");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkSubTypeId, x.WorkFailureReasonId })
                    .IsUnique();

                entity.HasOne<WorkSubType>()
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<WorkFailureReason>()
                    .WithMany()
                    .HasForeignKey(x => x.WorkFailureReasonId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<WorkFailureReasonResultLink>(entity =>
            {
                entity.ToTable("WorkFailureReasonResultLinks");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkFailureReasonId, x.WorkResolutionResultId })
                    .IsUnique();

                entity.HasOne<WorkFailureReason>()
                    .WithMany()
                    .HasForeignKey(x => x.WorkFailureReasonId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<WorkResolutionResult>()
                    .WithMany()
                    .HasForeignKey(x => x.WorkResolutionResultId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            #region V10 - İş Türü / İş Alt Türü Ek Eşleştirmeleri

            // Var olan WorkType ve WorkSubType kayıtlarına ek ilişki tanımlar.
            // Ana WorkSubType.WorkTypeId ve V9 katalog ilişkileri korunur.
            modelBuilder.Entity<WorkTypeSubTypeLink>(entity =>
            {
                entity.ToTable("WorkTypeSubTypeLinks");
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new { x.WorkTypeId, x.WorkSubTypeId })
                    .IsUnique();

                entity.HasOne(x => x.WorkType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkTypeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.WorkSubType)
                    .WithMany()
                    .HasForeignKey(x => x.WorkSubTypeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            #endregion

            // V31: Rezerve malzemeler onay öncesinde fiziksel stoktan düşülmez.
            modelBuilder.Entity<WorkOrderMaterialReservation>(e =>
            {
                e.ToTable("WorkOrderMaterialReservations");
                e.HasKey(x => x.Id);
                e.Property(x => x.Quantity).HasPrecision(18, 4);
                e.HasIndex(x => new { x.WarehouseId, x.MaterialId, x.IsActive });
                e.HasIndex(x => new { x.WorkOrderId, x.IsActive });
                e.HasOne(x => x.WorkOrder).WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.ReservedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            #region V28 İş Emri Gerçekleştirme
            modelBuilder.Entity<WorkOrderLaborEntry>(e =>
            {
                e.ToTable("WorkOrderLaborEntries");
                e.HasKey(x => x.Id);
                e.HasIndex(x => new { x.WorkOrderId, x.WorkedAt });
                e.HasOne<WorkOrder>().WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<TeamMember>().WithMany().HasForeignKey(x => x.TeamMemberId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
                e.Property(x => x.Note).HasMaxLength(500);
            });
            modelBuilder.Entity<WorkOrderAssetWork>(e =>
            {
                e.ToTable("WorkOrderAssetWorks");
                e.HasKey(x => x.Id);
                e.HasIndex(x => new { x.WorkOrderId, x.AssetId }).IsUnique();
                e.HasIndex(x => new { x.AssetId, x.WorkedAt });
                e.HasOne<WorkOrder>().WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<Asset>().WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
                e.Property(x => x.Description).HasMaxLength(1000);
            });
            modelBuilder.Entity<WorkOrderDiagnosis>(e =>
            {
                e.ToTable("WorkOrderDiagnoses");
                e.HasKey(x => x.Id);
                e.HasIndex(x => x.WorkOrderId).IsUnique();
                e.HasOne<WorkOrder>().WithMany().HasForeignKey(x => x.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<WorkFailureReason>().WithMany().HasForeignKey(x => x.WorkFailureReasonId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<WorkResolutionResult>().WithMany().HasForeignKey(x => x.WorkResolutionResultId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<User>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
                e.Property(x => x.Explanation).HasMaxLength(2000).IsRequired();
            });
            #endregion

            #region SQL Server Cascade Delete Prevention

            // SQL Server'daki multiple cascade paths
            // hatasini onlemek icin varsayilan Cascade
            // davranislarini NoAction olarak degistir.
            // Mevcut Restrict iliskileri korunur.

            foreach (var foreignKey in modelBuilder.Model
                .GetEntityTypes()
                .SelectMany(x => x.GetForeignKeys()))
            {
                if (foreignKey.DeleteBehavior == DeleteBehavior.Cascade)
                {
                    foreignKey.DeleteBehavior =
                        DeleteBehavior.NoAction;
                }
            }

            #endregion
        }

        #endregion
    }
}