using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkLicenseAndDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "dimensions",
                table: "creative_works",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "license",
                table: "creative_works",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "all-rights-reserved");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "dimensions",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "license",
                table: "creative_works");
        }
    }
}
