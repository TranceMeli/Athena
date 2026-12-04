using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AudioWorks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "duration_seconds",
                table: "media_assets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "audio_asset_id",
                table: "creative_works",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "credits",
                table: "creative_works",
                type: "text[]",
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "genre",
                table: "creative_works",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "media_kind",
                table: "creative_works",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Image");

            migrationBuilder.AddColumn<string>(
                name: "transcript",
                table: "creative_works",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_creative_works_audio_asset_id",
                table: "creative_works",
                column: "audio_asset_id");

            migrationBuilder.AddForeignKey(
                name: "fk_creative_works_media_assets_audio_asset_id",
                table: "creative_works",
                column: "audio_asset_id",
                principalTable: "media_assets",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_creative_works_media_assets_audio_asset_id",
                table: "creative_works");

            migrationBuilder.DropIndex(
                name: "ix_creative_works_audio_asset_id",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "duration_seconds",
                table: "media_assets");

            migrationBuilder.DropColumn(
                name: "audio_asset_id",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "credits",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "genre",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "media_kind",
                table: "creative_works");

            migrationBuilder.DropColumn(
                name: "transcript",
                table: "creative_works");
        }
    }
}
