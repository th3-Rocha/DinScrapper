using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jobnator.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScraperPaused : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "scraper_paused",
                table: "app_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "scraper_paused",
                table: "app_settings");
        }
    }
}
