using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record MemberActivity(string Code, decimal Count, decimal? Opportunities, bool Available);
public sealed record MemberAssessmentFacts(Guid TenantId, Guid CompanyId, Guid MembershipId, string? CompanyName,
    IReadOnlyList<string> Industries, DateTimeOffset WindowStart, DateTimeOffset WindowEnd,
    DateTimeOffset? MembershipEndsAt, bool AlreadyRenewed, int? ActiveSellPosts, bool FinancialRead,
    int? OverdueInvoices, DateTimeOffset? OldestDueAt, IReadOnlyList<MemberActivity> Activities);
public sealed record MemberAssessment(IReadOnlyList<string> Observations, IReadOnlyList<string> SuggestedActions);
public sealed record StoredMemberAssessment(string Version, MemberAssessmentFacts Facts, MemberAssessment Assessment);
public interface IEngagementAssessmentFacts
{
    Task<MemberAssessmentFacts> ReadAsync(Guid tenant, Guid company, bool financialRead, Guid correlation, CancellationToken ct);
}

public static class MemberAssessmentContract
{
    public const string Version = "member-support-v2";
    public static readonly string[] Codes = ["EVENTS_ATTENDED", "COMMUNITY_PARTICIPATIONS", "B2B_POSTS_PUBLISHED", "B2B_CONNECTIONS_MADE"];
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) } };
    private static readonly JsonSerializerOptions Snake = new() {Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) }, PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower};
    public static EngagementNarrativePreparation Prepare(MemberAssessmentFacts facts)
    {
        ReportingRules.Require(facts.TenantId!=Guid.Empty && facts.CompanyId!=Guid.Empty && facts.MembershipId!=Guid.Empty
            && facts.Activities is {Count:4} && facts.Activities.Select(a=>a.Code).Order().SequenceEqual(Codes.Order())
            && (facts.FinancialRead || facts.OverdueInvoices is null && facts.OldestDueAt is null),"AI_CONTRACT_INVALID",503);
        var text=JsonSerializer.Serialize(facts,Snake);
        ReportingRules.Require(System.Text.Encoding.UTF8.GetByteCount(text)<=16384,"AI_CONTRACT_INVALID",503);
        return new(text,Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Version+":"+text))).ToLowerInvariant(),"UNKNOWN");
    }
    public static MemberAssessmentFacts Facts(EngagementNarrativePreparation prepared)
        => JsonSerializer.Deserialize<MemberAssessmentFacts>(prepared.InteractionSummaryJson,Snake) ?? throw new InsightsFailure(503,"AI_CONTRACT_INVALID");
    public static void Validate(MemberAssessment value)
    {
        static bool Text(string? value)=>!string.IsNullOrWhiteSpace(value) && value.Length<=1200;
        ReportingRules.Require(value.Observations is {Count:>0 and <=6} && value.Observations.All(Text)
            && value.SuggestedActions is {Count:>0 and <=3} && value.SuggestedActions.All(Text),"AI_ENGAGEMENT_INVALID_RESPONSE",502);
    }

    public static StoredMemberAssessment? Read(string? text)
    {
        if(text is null)return null;
        try {
            var value=JsonSerializer.Deserialize<StoredMemberAssessment>(text,Json);
            if(value?.Version!=Version || value.Facts is null || value.Assessment is null)return null;
            Validate(value.Assessment);return value;
        }
        catch(JsonException){return null;}
        catch(InsightsFailure){return null;}
    }
    public static bool Financial(string? summary)
    {
        if (summary is null) return false;
        try { using var json = JsonDocument.Parse(summary); return json.RootElement.TryGetProperty("financial_read", out var value) && value.ValueKind == JsonValueKind.True; }
        catch (JsonException) { return false; }
    }
}
