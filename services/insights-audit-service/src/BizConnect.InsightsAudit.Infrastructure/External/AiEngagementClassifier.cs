using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Counts to the AI service's trained classifier; classes, probabilities and reason features back.</summary>
public sealed class AiEngagementClassifier(HttpClient http, OwnerProjectionSync owners) : IEngagementClassifier
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly HashSet<string> Features = ["events_attended", "community_participations", "b2b_posts_published",
        "b2b_connections_made", "activity_change", "months_to_term_end", "b2b_vs_association", "activity_vs_association"];
    private sealed record Reason(string Feature, string Effect, double Weight);
    private sealed record Member(Guid SubjectId, string Classification, double? Probability, Reason[] Reasons);
    private sealed record Model(string ModelVersion, string Algorithm, double Threshold, bool Synthetic, DateTimeOffset TrainedAt,
        int TrainingRows, Dictionary<string, double> TestMetrics, double? AppliedThreshold = null, bool Calibrated = false);
    private sealed record Result(Model Model, Member[] Members);
    private sealed record Failure(string Code);

    public async Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold,
        AssociationAverages? association, CancellationToken ct)
    {
        var body = new
        {
            tenant_id = tenant,
            threshold,
            association = association is null ? null : new
            {
                members = association.Members, events_attended = association.EventsAttended, events_offered = association.EventsOffered,
                community_participations = association.CommunityParticipations, community_offered = association.CommunityOffered,
                b2b_activity = association.B2BActivity, total_activity = association.TotalActivity
            },
            members = members.Select(m => new
            {
                subject_id = m.CompanyId, events_attended = m.EventsAttended, community_participations = m.CommunityParticipations,
                b2b_posts_published = m.B2BPostsPublished, b2b_connections_made = m.B2BConnectionsMade,
                previous_total = m.PreviousTotal, days_to_term_end = m.DaysToTermEnd,
                events_offered = m.EventsOffered, community_offered = m.CommunityOffered
            })
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, owners.Destination("ai-service", "internal/ai/engagement/classify"));
        request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owners.Token("ai-service", tenant, "ai.engagement.classify"));
        request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable
                && response.Content.Headers.ContentType?.MediaType == "application/json")
            {
                var failure = await response.Content.ReadFromJsonAsync<Failure>(Json, ct);
                if (failure?.Code == "AI_ENGAGEMENT_MODEL_UNAVAILABLE")
                    throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_MODEL_NOT_READY");
            }
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json",
                "AI_CLASSIFIER_UNAVAILABLE", InsightsFailureKind.Unavailable);
            var result = await response.Content.ReadFromJsonAsync<Result>(Json, ct);
            var asked = members.Select(m => m.CompanyId).ToHashSet();
            ReportingRules.Require(result?.Model is { ModelVersion.Length: > 0 and <= 64 } && result.Model.Algorithm is "logistic_regression" or "random_forest"
                && result.Members.Length == members.Count && result.Members.All(m => asked.Contains(m.SubjectId)
                    && Enum.TryParse<EngagementClassification>(m.Classification, out _) && m.Probability is null or (>= 0 and <= 1)
                    && m.Reasons.Length <= 3 && m.Reasons.All(r => Features.Contains(r.Feature) && r.Effect is "RAISES" or "LOWERS")),
                "AI_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
            var model = result!.Model;
            return new(new(model.ModelVersion, model.Algorithm, model.Threshold, model.Synthetic, model.TrainedAt, model.TrainingRows, model.TestMetrics,
                    model.AppliedThreshold ?? threshold ?? model.Threshold, model.Calibrated),
                result.Members.Select(m => new ClassifiedMember(m.SubjectId, Enum.Parse<EngagementClassification>(m.Classification), m.Probability,
                    m.Reasons.Select(r => new ClassifierReason(r.Feature, r.Effect, r.Weight)).ToArray())).ToArray());
        }
        catch (HttpRequestException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CLASSIFIER_UNAVAILABLE"); }
        catch (JsonException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CONTRACT_INVALID"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CLASSIFIER_UNAVAILABLE"); }
    }
}
