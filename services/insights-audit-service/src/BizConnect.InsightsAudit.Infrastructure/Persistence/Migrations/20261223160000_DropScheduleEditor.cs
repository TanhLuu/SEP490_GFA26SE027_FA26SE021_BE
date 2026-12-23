using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>Who last edited the classification schedule, and when, was stored but never read.</summary>
    public partial class DropScheduleEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "updated_at", table: "engagement_schedule_settings");
            migrationBuilder.DropColumn(name: "updated_by_account_id", table: "engagement_schedule_settings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(name: "updated_at", table: "engagement_schedule_settings",
                type: "timestamp with time zone", nullable: false, defaultValueSql: "now()");
            migrationBuilder.AddColumn<Guid>(name: "updated_by_account_id", table: "engagement_schedule_settings",
                type: "uuid", nullable: true);
        }
    }
}
