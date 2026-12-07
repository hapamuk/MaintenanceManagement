using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class işemrihareketlerinieklemek : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkOrderAssetWorks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false),
                    AssetId = table.Column<int>(type: "int", nullable: false),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    WorkedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderAssetWorks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkOrderAssetWorks_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderAssetWorks_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderAssetWorks_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkOrderDiagnoses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false),
                    WorkFailureReasonId = table.Column<int>(type: "int", nullable: false),
                    WorkResolutionResultId = table.Column<int>(type: "int", nullable: false),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderDiagnoses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkOrderDiagnoses_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderDiagnoses_WorkFailureReasons_WorkFailureReasonId",
                        column: x => x.WorkFailureReasonId,
                        principalTable: "WorkFailureReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderDiagnoses_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderDiagnoses_WorkResolutionResults_WorkResolutionResultId",
                        column: x => x.WorkResolutionResultId,
                        principalTable: "WorkResolutionResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkOrderLaborEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false),
                    TeamMemberId = table.Column<int>(type: "int", nullable: false),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    WorkedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderLaborEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkOrderLaborEntries_TeamMembers_TeamMemberId",
                        column: x => x.TeamMemberId,
                        principalTable: "TeamMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderLaborEntries_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderLaborEntries_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderAssetWorks_AssetId_WorkedAt",
                table: "WorkOrderAssetWorks",
                columns: new[] { "AssetId", "WorkedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderAssetWorks_RecordedByUserId",
                table: "WorkOrderAssetWorks",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderAssetWorks_WorkOrderId_AssetId",
                table: "WorkOrderAssetWorks",
                columns: new[] { "WorkOrderId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderDiagnoses_RecordedByUserId",
                table: "WorkOrderDiagnoses",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderDiagnoses_WorkFailureReasonId",
                table: "WorkOrderDiagnoses",
                column: "WorkFailureReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderDiagnoses_WorkOrderId",
                table: "WorkOrderDiagnoses",
                column: "WorkOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderDiagnoses_WorkResolutionResultId",
                table: "WorkOrderDiagnoses",
                column: "WorkResolutionResultId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLaborEntries_RecordedByUserId",
                table: "WorkOrderLaborEntries",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLaborEntries_TeamMemberId",
                table: "WorkOrderLaborEntries",
                column: "TeamMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLaborEntries_WorkOrderId_WorkedAt",
                table: "WorkOrderLaborEntries",
                columns: new[] { "WorkOrderId", "WorkedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkOrderAssetWorks");

            migrationBuilder.DropTable(
                name: "WorkOrderDiagnoses");

            migrationBuilder.DropTable(
                name: "WorkOrderLaborEntries");
        }
    }
}
