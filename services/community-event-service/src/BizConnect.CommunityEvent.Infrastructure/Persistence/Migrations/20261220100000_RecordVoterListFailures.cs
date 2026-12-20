using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

/// <summary>Records failed attempts to take a session's voter list, so organizers see why a started session is not accepting votes.</summary>
public partial class RecordVoterListFailures : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Tenant migrations run with the tenant schema on the search path.
        migrationBuilder.Sql("""
            ALTER TABLE voting_sessions
                ADD COLUMN eligibility_snapshot_failures integer NOT NULL DEFAULT 0,
                ADD COLUMN eligibility_snapshot_failed_at timestamp with time zone,
                ADD COLUMN eligibility_snapshot_error varchar(64);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE voting_sessions
                DROP COLUMN eligibility_snapshot_error,
                DROP COLUMN eligibility_snapshot_failed_at,
                DROP COLUMN eligibility_snapshot_failures;
            """);
    }
}
