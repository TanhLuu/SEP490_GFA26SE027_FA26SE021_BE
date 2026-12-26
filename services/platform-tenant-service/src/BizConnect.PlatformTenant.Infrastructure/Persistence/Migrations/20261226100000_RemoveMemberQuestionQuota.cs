using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

/// <summary>The Super Admin only chooses whether a plan includes the AI assistant. Monthly questions belong to each
/// association's membership packages, so the platform number is removed from every plan, sold ones included.</summary>
[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261226100000_RemoveMemberQuestionQuota")]
public sealed class RemoveMemberQuestionQuota : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // A plan whose number was 0 or missing had no assistant: keep it off once only the switch decides.
        migrationBuilder.Sql("""
            DELETE FROM plan_version_features selected
            USING feature_definitions feature
            WHERE feature.feature_id = selected.feature_id AND feature.code = 'AI_ACCESS'
              AND NOT EXISTS (
                SELECT 1 FROM plan_version_quotas granted
                JOIN quota_definitions quota ON quota.quota_id = granted.quota_id
                WHERE granted.plan_version_id = selected.plan_version_id
                  AND quota.code = 'AI_QUESTIONS_PER_MEMBER_MONTH' AND granted.limit_value > 0);
            DELETE FROM plan_version_quotas WHERE quota_id IN
                (SELECT quota_id FROM quota_definitions WHERE code = 'AI_QUESTIONS_PER_MEMBER_MONTH');
            DELETE FROM quota_definitions WHERE code = 'AI_QUESTIONS_PER_MEMBER_MONTH';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Data removal only: the former numbers can be recovered from a backup.
    }
}
