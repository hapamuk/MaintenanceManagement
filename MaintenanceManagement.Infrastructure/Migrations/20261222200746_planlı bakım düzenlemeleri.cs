using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class planlıbakımdüzenlemeleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_Teams_TeamId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_PlannedMaintenances_AssetId",
                table: "PlannedMaintenances");

            migrationBuilder.DropIndex(
                name: "IX_PlannedMaintenances_UnitId",
                table: "PlannedMaintenances");

            migrationBuilder.DropIndex(
                name: "IX_Assets_UnitId",
                table: "Assets");

            migrationBuilder.AlterColumn<int>(
                name: "TeamId",
                table: "WorkOrders",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<DateTime>(
                name: "AnchorDate",
                table: "PlannedMaintenances",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "PeriodCount",
                table: "PlannedMaintenances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PeriodUnit",
                table: "PlannedMaintenances",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Day");

            migrationBuilder.CreateTable(
                name: "PlannedMaintenanceDispatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlannedMaintenanceId = table.Column<int>(type: "int", nullable: false),
                    ScheduledForUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlannedMaintenanceDispatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlannedMaintenanceDispatches_PlannedMaintenances_PlannedMaintenanceId",
                        column: x => x.PlannedMaintenanceId,
                        principalTable: "PlannedMaintenances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlannedMaintenanceDispatches_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenances_AssetId_WorkSubTypeId_IsActive",
                table: "PlannedMaintenances",
                columns: new[] { "AssetId", "WorkSubTypeId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenances_UnitId_IsActive_NextMaintenanceDate",
                table: "PlannedMaintenances",
                columns: new[] { "UnitId", "IsActive", "NextMaintenanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Assets_UnitId_Name_Bakim",
                table: "Assets",
                columns: new[] { "UnitId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenanceDispatches_PlannedMaintenanceId_ScheduledForUtc",
                table: "PlannedMaintenanceDispatches",
                columns: new[] { "PlannedMaintenanceId", "ScheduledForUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenanceDispatches_WorkOrderId",
                table: "PlannedMaintenanceDispatches",
                column: "WorkOrderId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_Teams_TeamId",
                table: "WorkOrders",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_Teams_TeamId",
                table: "WorkOrders");

            migrationBuilder.DropTable(
                name: "PlannedMaintenanceDispatches");

            migrationBuilder.DropIndex(
                name: "IX_PlannedMaintenances_AssetId_WorkSubTypeId_IsActive",
                table: "PlannedMaintenances");

            migrationBuilder.DropIndex(
                name: "IX_PlannedMaintenances_UnitId_IsActive_NextMaintenanceDate",
                table: "PlannedMaintenances");

            migrationBuilder.DropIndex(
                name: "IX_Assets_UnitId_Name_Bakim",
                table: "Assets");

            migrationBuilder.DropColumn(
                name: "AnchorDate",
                table: "PlannedMaintenances");

            migrationBuilder.DropColumn(
                name: "PeriodCount",
                table: "PlannedMaintenances");

            migrationBuilder.DropColumn(
                name: "PeriodUnit",
                table: "PlannedMaintenances");

            migrationBuilder.AlterColumn<int>(
                name: "TeamId",
                table: "WorkOrders",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenances_AssetId",
                table: "PlannedMaintenances",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_PlannedMaintenances_UnitId",
                table: "PlannedMaintenances",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Assets_UnitId",
                table: "Assets",
                column: "UnitId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_Teams_TeamId",
                table: "WorkOrders",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id");
        }
    }
}
