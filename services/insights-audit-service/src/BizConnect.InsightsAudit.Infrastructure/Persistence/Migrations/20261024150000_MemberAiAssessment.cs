using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261024150000_MemberAiAssessment")]
public sealed class MemberAiAssessment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name:"assessment_json",table:"EngagementNarrativeJob",type:"jsonb",nullable:true);
        migrationBuilder.AddCheckConstraint(name:"ck_engagement_assessment_json",table:"EngagementNarrativeJob",sql:"assessment_json IS NULL OR (jsonb_typeof(assessment_json) = 'object' AND octet_length(assessment_json::text) <= 32768)");
        migrationBuilder.DropCheckConstraint(name:"ck_engagement_narrative_job_preparation",table:"EngagementNarrativeJob");
        migrationBuilder.AddCheckConstraint(name:"ck_engagement_narrative_job_preparation",table:"EngagementNarrativeJob",sql:Preparation);
    }
    private const string Preparation="(prepared_summary_json IS NULL AND subject_version IS NULL AND expected_level IS NULL) OR (prepared_summary_json IS NOT NULL AND subject_version IS NOT NULL AND expected_level IS NOT NULL AND expected_level IN ('LOW','MEDIUM','HIGH','UNKNOWN'))";
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE \"EngagementNarrativeJob\" SET prepared_summary_json=NULL, subject_version=NULL, expected_level=NULL WHERE expected_level='UNKNOWN'");
        migrationBuilder.DropCheckConstraint(name:"ck_engagement_narrative_job_preparation",table:"EngagementNarrativeJob");
        migrationBuilder.AddCheckConstraint(name:"ck_engagement_narrative_job_preparation",table:"EngagementNarrativeJob",sql:Preparation.Replace(",'UNKNOWN'",""));
        migrationBuilder.DropCheckConstraint(name:"ck_engagement_assessment_json",table:"EngagementNarrativeJob");
        migrationBuilder.DropColumn(name:"assessment_json",table:"EngagementNarrativeJob");
    }
}
