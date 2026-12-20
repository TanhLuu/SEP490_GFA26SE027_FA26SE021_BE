using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;

/// <summary>
/// Results shared with voters are now published with the close; the manual "publish results" step is gone.
/// Sessions closed before that, still waiting for a manager to publish, are published as of their close.
/// No notification is sent for them: they closed long ago, and voters see the results in their history.
/// </summary>
public partial class PublishPendingVotingResults : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Tenant migrations run with the tenant schema on the search path.
        migrationBuilder.Sql("""
            UPDATE voting_sessions SET published_at = coalesce(closed_at, closes_at)
            WHERE status = 'CLOSED' AND result_visibility = 'PUBLISHED_AFTER_CLOSE' AND published_at IS NULL;
            """);
    }

    // The published sessions cannot be told apart from those published by a close.
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
