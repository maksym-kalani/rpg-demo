using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RpgDemo.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AspNetRoles",
                columns: ["Id", "Name", "NormalizedName", "ConcurrencyStamp"],
                values: new object[,]
                {
                    { "1", "Admin", "ADMIN", Guid.NewGuid().ToString() },
                    { "2", "Moderator", "MODERATOR", Guid.NewGuid().ToString() },
                    { "3", "User", "USER", Guid.NewGuid().ToString() }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValues: ["1", "2", "3"]);
        }
    }
}
