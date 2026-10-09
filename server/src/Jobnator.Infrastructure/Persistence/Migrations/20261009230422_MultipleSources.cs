using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jobnator.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MultipleSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Jobs: keep existing LinkedIn rows by copying their id into the new external_id column.
            migrationBuilder.AddColumn<int>(name: "source", table: "jobs", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<string>(name: "external_id", table: "jobs", type: "character varying(300)", maxLength: 300, nullable: false, defaultValue: "");
            migrationBuilder.Sql("UPDATE jobs SET external_id = linked_in_id::text;");
            migrationBuilder.DropIndex(name: "ix_jobs_linked_in_id", table: "jobs");
            migrationBuilder.DropColumn(name: "linked_in_id", table: "jobs");
            migrationBuilder.CreateIndex(name: "ix_jobs_source_external_id", table: "jobs", columns: new[] { "source", "external_id" }, unique: true);

            // Seen postings are only a cache of dropped ids: rebuild the table with the new key.
            migrationBuilder.Sql("DELETE FROM seen_postings;");
            migrationBuilder.DropPrimaryKey(name: "pk_seen_postings", table: "seen_postings");
            migrationBuilder.DropColumn(name: "linked_in_id", table: "seen_postings");
            migrationBuilder.AddColumn<int>(name: "source", table: "seen_postings", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<string>(name: "external_id", table: "seen_postings", type: "character varying(300)", maxLength: 300, nullable: false, defaultValue: "");
            migrationBuilder.AddPrimaryKey(name: "pk_seen_postings", table: "seen_postings", columns: new[] { "source", "external_id" });

            // Existing profiles keep searching LinkedIn only.
            migrationBuilder.AddColumn<int[]>(name: "sources", table: "profiles", type: "integer[]", nullable: false, defaultValue: new[] { 0 });

            migrationBuilder.AddColumn<bool>(name: "notify_easy_apply_only", table: "app_settings", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<int>(name: "notify_max_applicants", table: "app_settings", type: "integer", nullable: true);
            migrationBuilder.AddColumn<int>(name: "notify_min_match_score", table: "app_settings", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int[]>(name: "notify_sources", table: "app_settings", type: "integer[]", nullable: false, defaultValue: new int[0]);
            migrationBuilder.AddColumn<int[]>(name: "notify_workplace_types", table: "app_settings", type: "integer[]", nullable: false, defaultValue: new int[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_seen_postings",
                table: "seen_postings");

            migrationBuilder.DropIndex(
                name: "ix_jobs_source_external_id",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "source",
                table: "seen_postings");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "seen_postings");

            migrationBuilder.DropColumn(
                name: "sources",
                table: "profiles");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "source",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "notify_easy_apply_only",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "notify_max_applicants",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "notify_min_match_score",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "notify_sources",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "notify_workplace_types",
                table: "app_settings");

            migrationBuilder.AddColumn<long>(
                name: "linked_in_id",
                table: "seen_postings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "linked_in_id",
                table: "jobs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddPrimaryKey(
                name: "pk_seen_postings",
                table: "seen_postings",
                column: "linked_in_id");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_linked_in_id",
                table: "jobs",
                column: "linked_in_id",
                unique: true);
        }
    }
}
