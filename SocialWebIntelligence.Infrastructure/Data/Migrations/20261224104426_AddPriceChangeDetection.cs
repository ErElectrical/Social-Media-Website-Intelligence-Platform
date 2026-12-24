using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialWebIntelligence.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceChangeDetection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PreviousSellingPrice",
                table: "CompetitorPriceObservations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceChangeAmount",
                table: "CompetitorPriceObservations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceChangePercentage",
                table: "CompetitorPriceObservations",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceChangeType",
                table: "CompetitorPriceObservations",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PreviousSellingPrice",
                table: "CompetitorPriceObservations");

            migrationBuilder.DropColumn(
                name: "PriceChangeAmount",
                table: "CompetitorPriceObservations");

            migrationBuilder.DropColumn(
                name: "PriceChangePercentage",
                table: "CompetitorPriceObservations");

            migrationBuilder.DropColumn(
                name: "PriceChangeType",
                table: "CompetitorPriceObservations");
        }
    }
}
