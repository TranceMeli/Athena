using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HideArchitectureDiscipline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "disciplines",
                keyColumn: "id",
                keyValue: new Guid("0194a6f1-0000-7000-8000-000000000008"),
                column: "is_active",
                value: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "disciplines",
                keyColumn: "id",
                keyValue: new Guid("0194a6f1-0000-7000-8000-000000000008"),
                column: "is_active",
                value: true);
        }
    }
}
