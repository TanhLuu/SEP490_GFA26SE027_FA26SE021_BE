using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenInputInvariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_voting_description_length",
                table: "voting_sessions",
                sql: "description IS NULL OR length(description) <= 10000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_survey_description_length",
                table: "surveys",
                sql: "description IS NULL OR length(description) <= 10000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_address_length",
                table: "events",
                sql: "address_text IS NULL OR length(address_text) <= 500");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_description_length",
                table: "events",
                sql: "description IS NULL OR length(description) <= 10000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_schedule_description_length",
                table: "event_schedule_items",
                sql: "description IS NULL OR length(description) <= 2000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_schedule_order",
                table: "event_schedule_items",
                sql: "sort_order >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_voting_description_length",
                table: "voting_sessions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_survey_description_length",
                table: "surveys");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_address_length",
                table: "events");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_description_length",
                table: "events");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_schedule_description_length",
                table: "event_schedule_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_schedule_order",
                table: "event_schedule_items");
        }
    }
}
