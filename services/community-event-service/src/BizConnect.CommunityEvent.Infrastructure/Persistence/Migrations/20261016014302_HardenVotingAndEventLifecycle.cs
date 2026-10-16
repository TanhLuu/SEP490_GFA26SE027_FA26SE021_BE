using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenVotingAndEventLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM events WHERE visibility = 'TARGETED') OR
                       EXISTS (SELECT 1 FROM event_registrations WHERE status = 'REJECTED') THEN
                        RAISE EXCEPTION 'Review legacy event visibility or registration status before migrating';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_events_visibility",
                table: "events");

            migrationBuilder.DropIndex(
                name: "ux_event_registrations_event_account",
                table: "event_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_registration_status",
                table: "event_registrations");

            migrationBuilder.AddColumn<decimal>(
                name: "minimum_turnout_percent",
                table: "voting_sessions",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "hold_expires_at",
                table: "event_registrations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE event_registrations r SET hold_expires_at = LEAST(r.registered_at + interval '15 minutes', e.starts_at, COALESCE(e.registration_closes_at, e.starts_at))
                FROM events e WHERE e.event_id = r.event_id AND r.status = 'PENDING_PAYMENT';
                """);
            migrationBuilder.AddCheckConstraint(
                name: "ck_voting_minimum_turnout",
                table: "voting_sessions",
                sql: "minimum_turnout_percent IS NULL OR (minimum_turnout_percent > 0 AND minimum_turnout_percent <= 100)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_visibility",
                table: "events",
                sql: "visibility IN ('MEMBERS_ONLY','PUBLIC')");

            migrationBuilder.CreateIndex(
                name: "ux_event_registrations_event_account",
                table: "event_registrations",
                columns: new[] { "event_id", "account_id" },
                unique: true,
                filter: "status <> 'CANCELLED'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_registration_status",
                table: "event_registrations",
                sql: "status IN ('PENDING_PAYMENT','CONFIRMED','CANCELLED','WAITLISTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM event_registrations GROUP BY event_id, account_id HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Registration history prevents restoring the old unique index';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_voting_minimum_turnout",
                table: "voting_sessions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_events_visibility",
                table: "events");

            migrationBuilder.DropIndex(
                name: "ux_event_registrations_event_account",
                table: "event_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_event_registration_status",
                table: "event_registrations");

            migrationBuilder.DropColumn(
                name: "minimum_turnout_percent",
                table: "voting_sessions");

            migrationBuilder.DropColumn(
                name: "hold_expires_at",
                table: "event_registrations");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_visibility",
                table: "events",
                sql: "visibility IN ('MEMBERS_ONLY','PUBLIC','TARGETED')");

            migrationBuilder.CreateIndex(
                name: "ux_event_registrations_event_account",
                table: "event_registrations",
                columns: new[] { "event_id", "account_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_event_registration_status",
                table: "event_registrations",
                sql: "status IN ('PENDING_PAYMENT','CONFIRMED','CANCELLED','WAITLISTED','REJECTED')");
        }
    }
}
