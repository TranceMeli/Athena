using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProfilesDisciplinesMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "avatar_asset_id",
                table: "artist_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "banner_asset_id",
                table: "artist_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bio",
                table: "artist_profiles",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "disciplines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_disciplines", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "external_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_external_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_external_links_artist_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "media_assets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    content_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_assets", x => x.id);
                    table.ForeignKey(
                        name: "fk_media_assets_artist_profiles_owner_profile_id",
                        column: x => x.owner_profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "artist_disciplines",
                columns: table => new
                {
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_artist_disciplines", x => new { x.profile_id, x.discipline_id });
                    table.ForeignKey(
                        name: "fk_artist_disciplines_artist_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_artist_disciplines_disciplines_discipline_id",
                        column: x => x.discipline_id,
                        principalTable: "disciplines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "media_variants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_variants", x => x.id);
                    table.ForeignKey(
                        name: "fk_media_variants_media_assets_asset_id",
                        column: x => x.asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "disciplines",
                columns: new[] { "id", "is_active", "name_key", "slug", "sort_order" },
                values: new object[,]
                {
                    { new Guid("0194a6f1-0000-7000-8000-000000000001"), true, "disciplines.music-audio", "music-audio", 10 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000002"), true, "disciplines.traditional-art", "traditional-art", 20 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000003"), true, "disciplines.digital-art", "digital-art", 30 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000004"), true, "disciplines.photography", "photography", 40 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000005"), true, "disciplines.cgi-3d", "cgi-3d", 50 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000006"), true, "disciplines.motion-video", "motion-video", 60 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000007"), true, "disciplines.graphic-design", "graphic-design", 70 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000008"), true, "disciplines.architecture", "architecture", 80 },
                    { new Guid("0194a6f1-0000-7000-8000-000000000009"), true, "disciplines.writing", "writing", 90 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_artist_profiles_avatar_asset_id",
                table: "artist_profiles",
                column: "avatar_asset_id");

            migrationBuilder.CreateIndex(
                name: "ix_artist_profiles_banner_asset_id",
                table: "artist_profiles",
                column: "banner_asset_id");

            migrationBuilder.CreateIndex(
                name: "ix_artist_disciplines_discipline_id",
                table: "artist_disciplines",
                column: "discipline_id");

            migrationBuilder.CreateIndex(
                name: "ix_disciplines_slug",
                table: "disciplines",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_external_links_profile_id",
                table: "external_links",
                column: "profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_owner_profile_id",
                table: "media_assets",
                column: "owner_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_variants_asset_id_name",
                table: "media_variants",
                columns: new[] { "asset_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_media_variants_storage_key",
                table: "media_variants",
                column: "storage_key",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_artist_profiles_media_assets_avatar_asset_id",
                table: "artist_profiles",
                column: "avatar_asset_id",
                principalTable: "media_assets",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_artist_profiles_media_assets_banner_asset_id",
                table: "artist_profiles",
                column: "banner_asset_id",
                principalTable: "media_assets",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_artist_profiles_media_assets_avatar_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_artist_profiles_media_assets_banner_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropTable(
                name: "artist_disciplines");

            migrationBuilder.DropTable(
                name: "external_links");

            migrationBuilder.DropTable(
                name: "media_variants");

            migrationBuilder.DropTable(
                name: "disciplines");

            migrationBuilder.DropTable(
                name: "media_assets");

            migrationBuilder.DropIndex(
                name: "ix_artist_profiles_avatar_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropIndex(
                name: "ix_artist_profiles_banner_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropColumn(
                name: "avatar_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropColumn(
                name: "banner_asset_id",
                table: "artist_profiles");

            migrationBuilder.DropColumn(
                name: "bio",
                table: "artist_profiles");
        }
    }
}
