using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Athena.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnonymizeCommentsOnAccountDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_comments_users_author_user_id",
                table: "comments");

            migrationBuilder.AlterColumn<Guid>(
                name: "author_user_id",
                table: "comments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddForeignKey(
                name: "fk_comments_users_author_user_id",
                table: "comments",
                column: "author_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_comments_users_author_user_id",
                table: "comments");

            migrationBuilder.AlterColumn<Guid>(
                name: "author_user_id",
                table: "comments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_comments_users_author_user_id",
                table: "comments",
                column: "author_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
