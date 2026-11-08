using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEngagementSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "engagement_schedule_settings",
                columns: table => new
                {
                    settings_id = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    interval_hours = table.Column<int>(type: "integer", nullable: false),
                    run_at_hour = table.Column<int>(type: "integer", nullable: false),
                    last_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_engagement_schedule_settings", x => x.settings_id);
                    table.CheckConstraint("ck_engagement_schedule_hour", "run_at_hour BETWEEN 0 AND 23");
                    table.CheckConstraint("ck_engagement_schedule_interval", "interval_hours BETWEEN 1 AND 168");
                    table.CheckConstraint("ck_engagement_schedule_singleton", "settings_id = 1");
                });

            migrationBuilder.InsertData(
                table: "engagement_schedule_settings",
                columns: new[] { "settings_id", "enabled", "interval_hours", "last_run_at", "run_at_hour", "updated_at", "updated_by_account_id", "version" },
                values: new object[] { 1, true, 24, null, 2, new DateTimeOffset(new DateTime(2026, 11, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 1 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "engagement_schedule_settings");
        }
    }
}
