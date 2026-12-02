using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class işemriparametreleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkFailureReasons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkFailureReasons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkFailureReasons_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkSubTypeUnitRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    UnitId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDefaultForRequests = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkSubTypeUnitRoutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeUnitRoutes_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeUnitRoutes_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkResolutionResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkFailureReasonId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkResolutionResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkResolutionResults_WorkFailureReasons_WorkFailureReasonId",
                        column: x => x.WorkFailureReasonId,
                        principalTable: "WorkFailureReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkFailureReasons_WorkSubTypeId_Name",
                table: "WorkFailureReasons",
                columns: new[] { "WorkSubTypeId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkResolutionResults_WorkFailureReasonId_Name",
                table: "WorkResolutionResults",
                columns: new[] { "WorkFailureReasonId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeUnitRoutes_UnitId",
                table: "WorkSubTypeUnitRoutes",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeUnitRoutes_WorkSubTypeId",
                table: "WorkSubTypeUnitRoutes",
                column: "WorkSubTypeId",
                unique: true,
                filter: "[IsActive] = 1 AND [IsDefaultForRequests] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeUnitRoutes_WorkSubTypeId_UnitId",
                table: "WorkSubTypeUnitRoutes",
                columns: new[] { "WorkSubTypeId", "UnitId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkResolutionResults");

            migrationBuilder.DropTable(
                name: "WorkSubTypeUnitRoutes");

            migrationBuilder.DropTable(
                name: "WorkFailureReasons");
        }
    }
}
