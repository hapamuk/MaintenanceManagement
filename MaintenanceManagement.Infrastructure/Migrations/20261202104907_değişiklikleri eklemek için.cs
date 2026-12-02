using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class değişikliklerieklemekiçin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkFailureReasonResultLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkFailureReasonId = table.Column<int>(type: "int", nullable: false),
                    WorkResolutionResultId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkFailureReasonResultLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkFailureReasonResultLinks_WorkFailureReasons_WorkFailureReasonId",
                        column: x => x.WorkFailureReasonId,
                        principalTable: "WorkFailureReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkFailureReasonResultLinks_WorkResolutionResults_WorkResolutionResultId",
                        column: x => x.WorkResolutionResultId,
                        principalTable: "WorkResolutionResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkSubTypeFailureReasonLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    WorkFailureReasonId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkSubTypeFailureReasonLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeFailureReasonLinks_WorkFailureReasons_WorkFailureReasonId",
                        column: x => x.WorkFailureReasonId,
                        principalTable: "WorkFailureReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeFailureReasonLinks_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkFailureReasonResultLinks_WorkFailureReasonId_WorkResolutionResultId",
                table: "WorkFailureReasonResultLinks",
                columns: new[] { "WorkFailureReasonId", "WorkResolutionResultId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkFailureReasonResultLinks_WorkResolutionResultId",
                table: "WorkFailureReasonResultLinks",
                column: "WorkResolutionResultId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeFailureReasonLinks_WorkFailureReasonId",
                table: "WorkSubTypeFailureReasonLinks",
                column: "WorkFailureReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeFailureReasonLinks_WorkSubTypeId_WorkFailureReasonId",
                table: "WorkSubTypeFailureReasonLinks",
                columns: new[] { "WorkSubTypeId", "WorkFailureReasonId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkFailureReasonResultLinks");

            migrationBuilder.DropTable(
                name: "WorkSubTypeFailureReasonLinks");
        }
    }
}
