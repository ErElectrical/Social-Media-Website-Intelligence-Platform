using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialWebIntelligence.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExtendSocialMediaAccountRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "PlatformAccountId",
                table: "SocialMediaAccounts",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "AccessTokenEncrypted",
                table: "SocialMediaAccounts",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "AccountType",
                table: "SocialMediaAccounts",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "SocialMediaAccounts",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ProfileUrl",
                table: "SocialMediaAccounts",
                type: "varchar(2048)",
                maxLength: 2048,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SocialMediaAccounts_ClientId_Platform_ProfileUrl",
                table: "SocialMediaAccounts",
                columns: new[] { "ClientId", "Platform", "ProfileUrl" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SocialMediaAccounts_ClientId_Platform_ProfileUrl",
                table: "SocialMediaAccounts");

            migrationBuilder.DropColumn(
                name: "AccountType",
                table: "SocialMediaAccounts");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "SocialMediaAccounts");

            migrationBuilder.DropColumn(
                name: "ProfileUrl",
                table: "SocialMediaAccounts");

            migrationBuilder.UpdateData(
                table: "SocialMediaAccounts",
                keyColumn: "PlatformAccountId",
                keyValue: null,
                column: "PlatformAccountId",
                value: "");

            migrationBuilder.AlterColumn<string>(
                name: "PlatformAccountId",
                table: "SocialMediaAccounts",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.UpdateData(
                table: "SocialMediaAccounts",
                keyColumn: "AccessTokenEncrypted",
                keyValue: null,
                column: "AccessTokenEncrypted",
                value: "");

            migrationBuilder.AlterColumn<string>(
                name: "AccessTokenEncrypted",
                table: "SocialMediaAccounts",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
