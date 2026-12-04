using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Works : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "creative_works",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(68)", maxLength: 68, nullable: false),
                    description = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: true),
                    discipline_slug = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    year = table.Column<int>(type: "integer", nullable: true),
                    medium = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    publish_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_creative_works", x => x.id);
                    table.CheckConstraint("ck_creative_works_publish_at_draft_only", "publish_at IS NULL OR visibility = 'Draft'");
                    table.CheckConstraint("ck_creative_works_slug_lowercase", "slug = lower(slug)");
                    table.ForeignKey(
                        name: "fk_creative_works_artist_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_images",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    alt_text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_images", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_images_creative_works_work_id",
                        column: x => x.work_id,
                        principalTable: "creative_works",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_work_images_media_assets_asset_id",
                        column: x => x.asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_share_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_share_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_work_share_links_creative_works_work_id",
                        column: x => x.work_id,
                        principalTable: "creative_works",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_creative_works_profile_id_slug",
                table: "creative_works",
                columns: new[] { "profile_id", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_creative_works_profile_id_visibility",
                table: "creative_works",
                columns: new[] { "profile_id", "visibility" });

            migrationBuilder.CreateIndex(
                name: "ix_work_images_asset_id",
                table: "work_images",
                column: "asset_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_images_work_id_position",
                table: "work_images",
                columns: new[] { "work_id", "position" });

            migrationBuilder.CreateIndex(
                name: "ix_work_share_links_token_hash",
                table: "work_share_links",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_work_share_links_work_id",
                table: "work_share_links",
                column: "work_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_images");

            migrationBuilder.DropTable(
                name: "work_share_links");

            migrationBuilder.DropTable(
                name: "creative_works");
        }
    }
}
