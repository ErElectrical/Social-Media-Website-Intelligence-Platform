using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SocialWebIntelligence.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClientOwnershipToMonitoredSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MonitoredSources_CompanyName_Platform_Url",
                table: "MonitoredSources");

            migrationBuilder.AddColumn<int>(
                name: "ClientId",
                table: "MonitoredSources",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonitoredSources_ClientId_CompanyName_Platform_Url",
                table: "MonitoredSources",
                columns: new[] { "ClientId", "CompanyName", "Platform", "Url" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MonitoredSources_Clients_ClientId",
                table: "MonitoredSources",
                column: "ClientId",
                principalTable: "Clients",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MonitoredSources_Clients_ClientId",
                table: "MonitoredSources");

            migrationBuilder.DropIndex(
                name: "IX_MonitoredSources_ClientId_CompanyName_Platform_Url",
                table: "MonitoredSources");

            migrationBuilder.DropColumn(
                name: "ClientId",
                table: "MonitoredSources");

            migrationBuilder.CreateIndex(
                name: "IX_MonitoredSources_CompanyName_Platform_Url",
                table: "MonitoredSources",
                columns: new[] { "CompanyName", "Platform", "Url" },
                unique: true);
        }
    }
}
