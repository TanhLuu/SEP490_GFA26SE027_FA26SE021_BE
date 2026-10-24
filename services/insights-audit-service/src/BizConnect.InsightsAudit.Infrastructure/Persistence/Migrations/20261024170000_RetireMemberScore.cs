using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations;

[DbContext(typeof(InsightsAuditDbContext))]
[Migration("20261024170000_RetireMemberScore")]
public sealed class RetireMemberScore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name:"ck_risk_level",table:"EngagementRiskProjection");
        migrationBuilder.DropColumn(name:"score",table:"EngagementRiskProjection");
        migrationBuilder.DropColumn(name:"risk_level",table:"EngagementRiskProjection");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Schema rollback cannot reconstruct deliberately removed historical scores.
        migrationBuilder.AddColumn<decimal>(name:"score",table:"EngagementRiskProjection",type:"numeric(10,4)",nullable:true);
        migrationBuilder.AddColumn<string>(name:"risk_level",table:"EngagementRiskProjection",type:"character varying(200)",maxLength:200,nullable:false,defaultValue:"UNKNOWN");
        migrationBuilder.AddCheckConstraint(name:"ck_risk_level",table:"EngagementRiskProjection",sql:"(score IS NULL AND risk_level = 'UNKNOWN') OR (score BETWEEN 0 AND 100 AND score IS NOT NULL AND risk_level IN ('LOW','MEDIUM','HIGH'))");
    }
}
