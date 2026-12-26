using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261226100000_FillPackageQuestionLimits")]
public sealed class FillPackageQuestionLimits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // An empty number meant "the platform plan's number". That number no longer exists, and empty would now mean
        // unlimited, so packages and paid terms that relied on it get 100, the number of both supplied platform plans.
        migrationBuilder.Sql("""
            UPDATE "MembershipPackageVersion" SET ai_questions_per_month = 100 WHERE ai_questions_per_month IS NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Data repair only. Which packages were empty is not recorded.
    }
}
