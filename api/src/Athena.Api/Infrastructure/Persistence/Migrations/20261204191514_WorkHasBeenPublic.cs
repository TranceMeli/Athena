using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkHasBeenPublic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "has_been_public",
                table: "creative_works",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Bestehende oeffentliche oder geplante Werke gelten als veroeffentlicht: ihre Adresse bleibt stabil.
            migrationBuilder.Sql("UPDATE creative_works SET has_been_public = TRUE WHERE visibility = 'Public' OR publish_at IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "has_been_public",
                table: "creative_works");
        }
    }
}
