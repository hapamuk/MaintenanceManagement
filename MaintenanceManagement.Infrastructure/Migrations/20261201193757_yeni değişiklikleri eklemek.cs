using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class yenideğişikliklerieklemek : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkSubTypeRoleAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkSubTypeRoleAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeRoleAssignments_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeRoleAssignments_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeRoleAssignments_RoleId",
                table: "WorkSubTypeRoleAssignments",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeRoleAssignments_WorkSubTypeId_RoleId",
                table: "WorkSubTypeRoleAssignments",
                columns: new[] { "WorkSubTypeId", "RoleId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkSubTypeRoleAssignments");
        }
    }
}
