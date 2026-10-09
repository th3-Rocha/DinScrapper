using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jobnator.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScraperAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "duplicate_key",
                table: "jobs",
                type: "character varying(800)",
                maxLength: 800,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "notified_at",
                table: "jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_health_alert_at",
                table: "app_settings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "time_zone",
                table: "app_settings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "seen_postings",
                columns: table => new
                {
                    linked_in_id = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_seen_postings", x => x.linked_in_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_jobs_duplicate_key",
                table: "jobs",
                column: "duplicate_key");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_notified_at",
                table: "jobs",
                column: "notified_at");

            migrationBuilder.CreateIndex(
                name: "ix_seen_postings_seen_at",
                table: "seen_postings",
                column: "seen_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "seen_postings");

            migrationBuilder.DropIndex(
                name: "ix_jobs_duplicate_key",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "ix_jobs_notified_at",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "duplicate_key",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "notified_at",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "last_health_alert_at",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "time_zone",
                table: "app_settings");
        }
    }
}
