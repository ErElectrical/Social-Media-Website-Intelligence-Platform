using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialWebIntelligence.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWebsiteCollectionAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WebsiteCollectionAttempts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CompetitorWebsiteId = table.Column<int>(type: "int", nullable: false),
                    CollectionMethod = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatusCode = table.Column<int>(type: "int", nullable: true),
                    FinalUrl = table.Column<string>(type: "varchar(2048)", maxLength: 2048, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AccessibilityStatus = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FailureReason = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ResponseTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    CollectedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    WebsiteCollectionId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebsiteCollectionAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WebsiteCollectionAttempts_CompetitorWebsites_CompetitorWebsi~",
                        column: x => x.CompetitorWebsiteId,
                        principalTable: "CompetitorWebsites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WebsiteCollectionAttempts_WebsiteCollections_WebsiteCollecti~",
                        column: x => x.WebsiteCollectionId,
                        principalTable: "WebsiteCollections",
                        principalColumn: "Id");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteCollectionAttempts_CompetitorWebsiteId_CollectedAt",
                table: "WebsiteCollectionAttempts",
                columns: new[] { "CompetitorWebsiteId", "CollectedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteCollectionAttempts_WebsiteCollectionId",
                table: "WebsiteCollectionAttempts",
                column: "WebsiteCollectionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WebsiteCollectionAttempts");
        }
    }
}
