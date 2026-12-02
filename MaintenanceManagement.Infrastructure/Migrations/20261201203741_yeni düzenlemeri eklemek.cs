using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MaintenanceManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class yenidüzenlemerieklemek : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkSubTypeRoleScopes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkSubTypeId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkSubTypeRoleScopes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeRoleScopes_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkSubTypeRoleScopes_WorkSubTypes_WorkSubTypeId",
                        column: x => x.WorkSubTypeId,
                        principalTable: "WorkSubTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeRoleScopes_RoleId",
                table: "WorkSubTypeRoleScopes",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkSubTypeRoleScopes_WorkSubTypeId_RoleId_Scope",
                table: "WorkSubTypeRoleScopes",
                columns: new[] { "WorkSubTypeId", "RoleId", "Scope" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkSubTypeRoleScopes");
        }
    }
}
