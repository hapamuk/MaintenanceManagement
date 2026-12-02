using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class değişiklikleriekle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkTypeSubTypeLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTypeId = table.Column<int>(type: "int", nullable: false),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTypeSubTypeLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTypeSubTypeLinks_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTypeSubTypeLinks_WorkTypes_WorkTypeId",
                        column: x => x.WorkTypeId,
                        principalTable: "WorkTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTypeSubTypeLinks_WorkSubTypeId",
                table: "WorkTypeSubTypeLinks",
                column: "WorkSubTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTypeSubTypeLinks_WorkTypeId_WorkSubTypeId",
                table: "WorkTypeSubTypeLinks",
                columns: new[] { "WorkTypeId", "WorkSubTypeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkTypeSubTypeLinks");
        }
    }
}
