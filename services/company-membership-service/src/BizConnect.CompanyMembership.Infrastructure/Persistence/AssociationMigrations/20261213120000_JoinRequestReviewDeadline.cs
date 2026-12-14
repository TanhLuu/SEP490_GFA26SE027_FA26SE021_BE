using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

/// <summary>Join requests are sent when created (no draft) and the association has 30 days to decide. Drafts never
/// reached the association and are removed; a request already waiting gets 30 days from today; decided requests keep
/// the deadline they would have had, for the record.</summary>
[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261213120000_JoinRequestReviewDeadline")]
public sealed class JoinRequestReviewDeadline : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "expires_at", table: "MembershipApplication", type: "timestamptz", nullable: true);
        migrationBuilder.Sql("""
            DELETE FROM "MembershipApplication" WHERE status = 'DRAFT';
            UPDATE "MembershipApplication"
            SET expires_at = (date_trunc('day', (CASE WHEN status = 'SUBMITTED' THEN now() ELSE submitted_at END) AT TIME ZONE 'Asia/Ho_Chi_Minh')
                + interval '31 days' - interval '1 microsecond') AT TIME ZONE 'Asia/Ho_Chi_Minh'
            WHERE submitted_at IS NOT NULL;
            """);
        migrationBuilder.DropCheckConstraint(name: "CK_MembershipApplication_status", table: "MembershipApplication");
        migrationBuilder.AddCheckConstraint(name: "CK_MembershipApplication_status", table: "MembershipApplication",
            sql: "\"status\" IN ('SUBMITTED', 'APPROVED', 'REJECTED', 'WITHDRAWN', 'EXPIRED')");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""UPDATE "MembershipApplication" SET status = 'SUBMITTED' WHERE status = 'EXPIRED';""");
        migrationBuilder.DropCheckConstraint(name: "CK_MembershipApplication_status", table: "MembershipApplication");
        migrationBuilder.AddCheckConstraint(name: "CK_MembershipApplication_status", table: "MembershipApplication",
            sql: "\"status\" IN ('DRAFT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
        migrationBuilder.DropColumn(name: "expires_at", table: "MembershipApplication");
    }
}
