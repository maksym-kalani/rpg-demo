using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RpgDemo.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedAdminUser : Migration
    {
        private const string AdminUserId = "00000000-0000-0000-0000-000000000001";
        private const string AdminRoleId = "1"; // Matches SeedRoles migration

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AspNetUsers",
                columns: ["Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                    "EmailConfirmed", "PasswordHash", "SecurityStamp", "ConcurrencyStamp",
                    "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount",
                    "CreatedAt"],
                values: new object[]
                {
                    AdminUserId,
                    "admin@rpgdemo.local",
                    "ADMIN@RPGDEMO.LOCAL",
                    "admin@rpgdemo.local",
                    "ADMIN@RPGDEMO.LOCAL",
                    true,
                    "AQAAAAIAAYagAAAAEJEiAm1wKWF8E0J0W991XlmxdQNqC8WQtRht01O7JKiFXzRC19TUBpaBIiJXUigG0A==",
                    Guid.NewGuid().ToString(),
                    Guid.NewGuid().ToString(),
                    false,
                    false,
                    true,
                    0,
                    DateTime.UtcNow
                });

            migrationBuilder.InsertData(
                table: "AspNetUserRoles",
                columns: ["UserId", "RoleId"],
                values: new object[] { AdminUserId, AdminRoleId });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AspNetUserRoles",
                keyColumns: ["UserId", "RoleId"],
                keyValues: new object[] { AdminUserId, AdminRoleId });

            migrationBuilder.DeleteData(
                table: "AspNetUsers",
                keyColumn: "Id",
                keyValue: AdminUserId);
        }
    }
}
