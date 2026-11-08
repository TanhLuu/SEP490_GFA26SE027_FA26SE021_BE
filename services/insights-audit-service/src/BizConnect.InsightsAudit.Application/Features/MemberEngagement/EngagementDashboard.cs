using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record EngagementDashboardRow(Guid CompanyId,Guid? MembershipId,string? CompanyName,IReadOnlyList<string> Industries,
    DateTimeOffset? AnalyzedAt, IReadOnlyList<string> Observations, string? AnalysisVersion,
    EngagementNarrativeView? Recommendation,bool CanExplain, MemberAssessment? Assessment=null,MemberAssessmentFacts? Facts=null,
    EngagementFlagView? Flag=null);
public sealed record EngagementDashboardPage(IReadOnlyList<EngagementDashboardRow> Items,int Page,int Size,int Total,DateTimeOffset EvaluatedAt,
    EngagementSummary? Summary=null,EngagementModelView? Model=null);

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

    public static EngagementFlagView? Flag(MemberEngagementFlag? flag)
    {
        if (flag is null || EngagementFlagJson.Features(flag.FeaturesJson) is not { } features) return null;
        return new(flag.Classification, flag.Probability is { } p ? (double)p : null, EngagementFlagJson.Reasons(flag.ReasonsJson),
            features.Activities, features.DaysToTermEnd, features.AlreadyRenewed, flag.EvaluatedAt);
    }

    /// <summary>Filter and order before paging: attention first by likelihood, or the nearest term end first.</summary>
    public static IEnumerable<EngagementDashboardRow> Apply(IEnumerable<EngagementDashboardRow> rows, EngagementQuery? query)
    {
        query ??= new();
        if (query.Classification is { } wanted) rows = rows.Where(r => r.Flag?.Classification == wanted);
        return query.Sort switch
        {
            EngagementSort.Attention => rows.OrderBy(r => r.Flag?.Classification == EngagementClassification.NEEDS_ATTENTION ? 0 : 1)
                .ThenByDescending(r => r.Flag?.Probability ?? -1).ThenBy(r => r.CompanyName),
            EngagementSort.TermEnd => rows.OrderBy(r => r.Flag?.DaysToTermEnd ?? int.MaxValue).ThenBy(r => r.CompanyName),
            _ => rows.OrderBy(r => r.CompanyName).ThenBy(r => r.CompanyId)
        };
    }

    public static EngagementSummary Summary(IReadOnlyList<EngagementDashboardRow> rows, EngagementEvaluation? last, EngagementEvaluation? monthEarlier)
    {
        int Count(EngagementClassification c) => rows.Count(r => r.Flag?.Classification == c);
        var flagged = rows.Where(r => r.Flag is not null).Select(r => r.Flag!).ToArray();
        return new(rows.Count, Count(EngagementClassification.NEEDS_ATTENTION), Count(EngagementClassification.NORMAL),
            Count(EngagementClassification.INSUFFICIENT_DATA), rows.Count - flagged.Length,
            flagged.Count(f => !f.AlreadyRenewed && f.DaysToTermEnd is <= EngagementFlagRules.ExpiringWithinDays),
            flagged.Count(f => f.Activities.Any(a => a.Current > 0)), flagged.Count(f => f.Activities.Any(a => a.Previous > 0)),
            monthEarlier?.NeedsAttention, last?.EvaluatedAt);
    }
}
