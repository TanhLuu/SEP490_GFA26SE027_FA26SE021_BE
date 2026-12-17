using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

public partial class RevokeManualAttendance : Migration
{
    private const string Index = "ux_attendances_event_registration";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>("revoked_at", "attendances", nullable: true);
        migrationBuilder.AddColumn<Guid>("revoked_by_account_id", "attendances", nullable: true);
        migrationBuilder.AddColumn<string>("revoke_reason", "attendances", maxLength: 500, nullable: true);
        migrationBuilder.DropIndex(Index, "attendances");
        migrationBuilder.CreateIndex(Index, "attendances", new[] { "event_id", "registration_id" },
            unique: true, filter: "revoked_at IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Never silently turn a revoked check-in back into attendance or discard its audit trail.
        migrationBuilder.Sql("""
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM attendances WHERE revoked_at IS NOT NULL) THEN
                    RAISE EXCEPTION 'Cannot roll back while revoked attendance records exist';
                END IF;
            END $$;
            """);
        migrationBuilder.DropIndex(Index, "attendances");
        migrationBuilder.CreateIndex(Index, "attendances", new[] { "event_id", "registration_id" }, unique: true);
        migrationBuilder.DropColumn("revoke_reason", "attendances");
        migrationBuilder.DropColumn("revoked_by_account_id", "attendances");
        migrationBuilder.DropColumn("revoked_at", "attendances");
    }
}
