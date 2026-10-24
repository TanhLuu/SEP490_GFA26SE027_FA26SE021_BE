using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Xunit;
namespace BizConnect.InsightsAudit.UnitTests;
public sealed class EngagementDashboardTests
{
    private static readonly DateTimeOffset Now=new(2026,10,24,8,0,0,TimeSpan.Zero);
    private static readonly Guid Tenant=Guid.NewGuid(),Company=Guid.NewGuid(),Membership=Guid.NewGuid();
    private static EngagementRiskProjection Legacy()=>new(){TenantId=Tenant,CompanyId=Company,MembershipId=Membership,RiskProbability=.87m,SourceCalculatedAt=Now};
    private static MemberAssessmentFacts Facts(bool financial=false)=>new(Tenant,Company,Membership,"Công ty A",[],Now.AddDays(-30),Now,Now.AddDays(10),false,0,financial,
        financial?2:null,null,MemberAssessmentContract.Codes.Select(code=>new MemberActivity(code,0,null,true)).ToArray());
    private static MemberAssessment Assessment()=>new(["Chưa ghi nhận hoạt động."],["Trao đổi nhu cầu doanh nghiệp."]);
    [Fact] public void LegacyRulesAndMlNeverPopulateTheModelDashboard()
    {
        var row=EngagementDashboard.Row(Legacy(),Now);
        Assert.Null(typeof(EngagementRiskProjection).GetProperty("Score"));Assert.Null(typeof(EngagementRiskProjection).GetProperty("RiskLevel"));
        Assert.Empty(row.Observations);Assert.Null(row.Recommendation);Assert.True(row.CanExplain);
    }
    [Fact] public void SupportSummaryHasOnlyObservedFactsAndActionsWithoutScoreOrRiskProperties()
    {
        var facts=Facts();var value=Assessment();MemberAssessmentContract.Validate(value,facts);
        var job=new EngagementNarrativeJob{AnalysisId=Guid.NewGuid(),CompletedAt=Now,SubjectVersion="version"};
        var row=EngagementDashboard.Row(Legacy(),Now,false,new(MemberAssessmentContract.Version,facts,value),job);
        Assert.Equal(value.Observations,row.Observations);
        var fields=typeof(MemberAssessment).GetProperties().Select(p=>p.Name).ToArray();
        Assert.Equal(new[]{"Observations","SuggestedActions"},fields);
        Assert.Null(MemberAssessmentContract.Read("{\"version\":\"member-assessment-v1\"}"));
        Assert.Equal(value.SuggestedActions, row.Recommendation!.Assessment!.SuggestedActions);
        Assert.Null(EngagementDashboard.Row(Legacy(),Now,false,new(MemberAssessmentContract.Version,Facts(true),value),job).Assessment);
        Assert.Null(EngagementDashboard.Row(Legacy(),Now,false,new(MemberAssessmentContract.Version,facts with{TenantId=Guid.NewGuid()},value),job).Assessment);
    }
    [Fact] public void FactsHaveFourCriteriaNoPrescribedScoreAndStablePermissionScopedIdentity()
    {
        var basic=MemberAssessmentContract.Prepare(Facts());var finance=MemberAssessmentContract.Prepare(Facts(true));
        Assert.NotEqual(basic.SubjectVersion,finance.SubjectVersion);Assert.Equal("UNKNOWN",basic.ExpectedLevel);
        Assert.DoesNotContain("OWNER_SIGNED_IN",basic.InteractionSummaryJson);Assert.DoesNotContain("weight",basic.InteractionSummaryJson);
        Assert.False(MemberAssessmentContract.Financial(basic.InteractionSummaryJson));Assert.True(MemberAssessmentContract.Financial(finance.InteractionSummaryJson));
        var unavailable=Facts() with{Activities=Facts().Activities.Select(a=>a with{Available=false}).ToArray()};
        MemberAssessmentContract.Validate(Assessment(),unavailable);
    }
}
