using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipPackagesCompatibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""

ALTER TABLE article_audiences DROP CONSTRAINT ck_article_audiences_type;
UPDATE article_audiences SET audience_type='MEMBERSHIP_PACKAGE' WHERE audience_type='MEMBERSHIP_TIER';
ALTER TABLE article_audiences ADD CONSTRAINT ck_article_audiences_type CHECK (audience_type IN ('MEMBERSHIP_PACKAGE','ORGANIZATION_UNIT','COMPANY','ACCOUNT'));
ALTER TABLE survey_audiences DROP CONSTRAINT ck_survey_audience;
UPDATE survey_audiences SET audience_type='MEMBERSHIP_PACKAGE' WHERE audience_type='MEMBERSHIP_TIER';
ALTER TABLE survey_audiences ADD CONSTRAINT ck_survey_audience CHECK ((audience_type='ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type IN ('MEMBERSHIP_PACKAGE','ORGANIZATION_UNIT','COMPANY') AND audience_id IS NOT NULL));

""");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Membership package data requires an explicit backup and compatibility conversion before downgrade.");
    }
}
