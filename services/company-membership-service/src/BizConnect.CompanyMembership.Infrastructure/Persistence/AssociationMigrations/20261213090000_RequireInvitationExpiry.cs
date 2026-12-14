using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

/// <summary>Invitations are answered within 30 days at most. An invitation sent without a deadline gets its
/// sending day + 30 days (end of that day); one older than that is expired from now on (its status turns EXPIRED on the next read).</summary>
[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261213090000_RequireInvitationExpiry")]
public sealed class RequireInvitationExpiry : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The end of the 30th day after sending, in Vietnam time: the same deadline the application now gives.
        migrationBuilder.Sql("""
            UPDATE "MembershipInvitation"
            SET expires_at = (date_trunc('day', created_at AT TIME ZONE 'Asia/Ho_Chi_Minh') + interval '31 days' - interval '1 microsecond')
                AT TIME ZONE 'Asia/Ho_Chi_Minh'
            WHERE expires_at IS NULL;
            """);
        migrationBuilder.AlterColumn<DateTimeOffset>(name: "expires_at", table: "MembershipInvitation", type: "timestamptz",
            nullable: false, oldClrType: typeof(DateTimeOffset), oldType: "timestamptz", oldNullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AlterColumn<DateTimeOffset>(name: "expires_at", table: "MembershipInvitation", type: "timestamptz",
            nullable: true, oldClrType: typeof(DateTimeOffset), oldType: "timestamptz");
}
