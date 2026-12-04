using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CollectionsAndSocial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "featured_order",
                table: "creative_works",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "favorites",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_favorites", x => new { x.user_id, x.kind, x.target_id });
                    table.ForeignKey(
                        name: "fk_favorites_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "follows",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_follows", x => new { x.user_id, x.profile_id });
                    table.ForeignKey(
                        name: "fk_follows_artist_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_follows_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_collections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    slug = table.Column<string>(type: "character varying(68)", maxLength: 68, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    publish_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_collections", x => x.id);
                    table.CheckConstraint("ck_work_collections_publish_at_draft_only", "publish_at IS NULL OR visibility = 'Draft'");
                    table.CheckConstraint("ck_work_collections_slug_lowercase", "slug = lower(slug)");
                    table.ForeignKey(
                        name: "fk_work_collections_artist_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "artist_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "collection_items",
                columns: table => new
                {
                    collection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collection_items", x => new { x.collection_id, x.work_id });
                    table.ForeignKey(
                        name: "fk_collection_items_creative_works_work_id",
                        column: x => x.work_id,
                        principalTable: "creative_works",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_collection_items_work_collections_collection_id",
                        column: x => x.collection_id,
                        principalTable: "work_collections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "collection_share_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    collection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_collection_share_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_collection_share_links_work_collections_collection_id",
                        column: x => x.collection_id,
                        principalTable: "work_collections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_creative_works_profile_id_featured_order",
                table: "creative_works",
                columns: new[] { "profile_id", "featured_order" },
                unique: true,
                filter: "featured_order IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_creative_works_featured_order_range",
                table: "creative_works",
                sql: "featured_order IS NULL OR featured_order BETWEEN 1 AND 3");

            migrationBuilder.CreateIndex(
                name: "ix_collection_items_collection_id_position",
                table: "collection_items",
                columns: new[] { "collection_id", "position" });

            migrationBuilder.CreateIndex(
                name: "ix_collection_items_work_id",
                table: "collection_items",
                column: "work_id");

            migrationBuilder.CreateIndex(
                name: "ix_collection_share_links_collection_id",
                table: "collection_share_links",
                column: "collection_id");

            migrationBuilder.CreateIndex(
                name: "ix_collection_share_links_token_hash",
                table: "collection_share_links",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_favorites_user_id_created_at",
                table: "favorites",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_follows_profile_id",
                table: "follows",
                column: "profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_follows_user_id_created_at",
                table: "follows",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_work_collections_profile_id_kind",
                table: "work_collections",
                columns: new[] { "profile_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_work_collections_profile_id_slug",
                table: "work_collections",
                columns: new[] { "profile_id", "slug" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "collection_items");

            migrationBuilder.DropTable(
                name: "collection_share_links");

            migrationBuilder.DropTable(
                name: "favorites");

            migrationBuilder.DropTable(
                name: "follows");

            migrationBuilder.DropTable(
                name: "work_collections");

            migrationBuilder.DropIndex(
                name: "ix_creative_works_profile_id_featured_order",
                table: "creative_works");

            migrationBuilder.DropCheckConstraint(
                name: "ck_creative_works_featured_order_range",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "featured_order",
                table: "creative_works");
        }
    }
}
