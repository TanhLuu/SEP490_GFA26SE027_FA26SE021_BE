using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record EngagementDashboardRow(Guid CompanyId,Guid? MembershipId,string? CompanyName,IReadOnlyList<string> Industries,
    DateTimeOffset? AnalyzedAt, IReadOnlyList<string> Observations, string? AnalysisVersion,
    EngagementNarrativeView? Recommendation,bool CanExplain, MemberAssessment? Assessment=null,MemberAssessmentFacts? Facts=null);
public sealed record EngagementDashboardPage(IReadOnlyList<EngagementDashboardRow> Items,int Page,int Size,int Total,DateTimeOffset EvaluatedAt);

/// <summary>Only evidence-grounded observations and support suggestions populate the current page.</summary>
public static class EngagementDashboard
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) } };
    public static EngagementDashboardRow Row(EngagementRiskProjection member,bool financialRead=false,
        StoredMemberAssessment? result=null,EngagementNarrativeJob? job=null)
    {
        var context=Context(member.ContextJson);
        if(result is not null && (result.Facts.TenantId!=member.TenantId || result.Facts.CompanyId!=member.CompanyId
            || result.Facts.FinancialRead!=financialRead || result.Facts.MembershipId!=member.MembershipId))result=null;
        var assessment=result?.Assessment;var facts=result?.Facts;
        var recommendation=assessment is null||job is null?null:new EngagementNarrativeView(job.AnalysisId!.Value,
            "UNKNOWN",string.Join("\n",assessment.SuggestedActions),true,RationaleSource.AI,assessment,facts);
        return new(member.CompanyId,member.MembershipId,facts?.CompanyName??context?.CompanyName,facts?.Industries??context?.Industries??[],
            assessment is null?null:job?.CompletedAt, assessment?.Observations??[],assessment is null?null:job?.SubjectVersion,
            recommendation,member.MembershipId is {} id&&id!=Guid.Empty,assessment,facts);
    }

    public static EngagementMemberContext? Context(string? json)
    {
        if (json is not { Length: > 0 and <= 16384 }) return null;
        try
        {
            var value = JsonSerializer.Deserialize<EngagementMemberContext>(json, Json);
            return value is not null && value.Industries is { Count: <= 20 }
                && value.Industries.All(name => name is { Length: > 0 and <= 300 })
                && (value.CompanyName is null or { Length: <= 300 })
                && (value.ActiveSellPosts is null or >= 0) && (value.OverdueInvoices is null or >= 0)
                ? value : null;
        }
        catch (JsonException) { return null; }
    }


}
