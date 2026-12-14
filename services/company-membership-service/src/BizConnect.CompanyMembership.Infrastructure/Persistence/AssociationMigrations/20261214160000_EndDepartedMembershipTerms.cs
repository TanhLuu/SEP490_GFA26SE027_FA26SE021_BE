using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261214160000_EndDepartedMembershipTerms")]
public sealed class EndDepartedMembershipTerms : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A membership ID survives rejoining. Only end terms bought before a recorded departure.
        migrationBuilder.Sql("""
            WITH departures AS (
                SELECT s.subscription_id, min(h.occurred_at) AS left_at
                FROM "MembershipPackageSubscription" s
                JOIN "MembershipHistory" h ON h.membership_id = s.membership_id
                WHERE s.status = 'PAID' AND s.replaced_at IS NULL
                  AND h.event_type IN ('LEFT', 'TERMINATED') AND h.to_status = 'CANCELLED'
                  AND h.occurred_at >= s.created_at AND h.occurred_at < s.ends_at
                GROUP BY s.subscription_id
            )
            UPDATE "MembershipPackageSubscription" s
            SET replaced_at = greatest(s.starts_at, d.left_at)
            FROM departures d
            WHERE s.subscription_id = d.subscription_id;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Data repair only. Restoring old entitlements could overlap new paid terms.
    }
}
