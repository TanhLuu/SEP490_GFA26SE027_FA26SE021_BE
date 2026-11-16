using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed class AiEngagementNarrative(HttpClient http, OwnerProjectionSync owners, IEngagementAssessmentFacts facts,
    IEngagementFlagStore? flags = null) : IEngagementNarrative
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) }, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public async Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
        => await AnalyzePreparedAsync(tenant, company, requestId, await PrepareAsync(tenant, company, requestId, ct), ct);

    public async Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
    {
        var snapshot = await facts.ReadAsync(tenant, company, false, requestId, ct);
        if (flags is not null) snapshot = MemberAssessmentContract.WithClassification(snapshot, await flags.LatestForAsync(tenant, company, ct));
        return MemberAssessmentContract.Prepare(snapshot);
    }

    public async Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct)
    {
        var body = new { tenant_id = tenant, retrieval_query = "association company membership",
            external_source_ids = new[] { company.ToString("D"), tenant.ToString("D") },
            source_types = new[] { "ASSOCIATION_PROFILE", "COMPANY_PUBLIC_PROFILE" }, top_k = 5,
            subject_type = "MEMBERSHIP_ASSESSMENT", external_subject_id = company.ToString("D"),
            subject_version = preparation.SubjectVersion,
            interaction_summary = preparation.InteractionSummaryJson };
        using var request = new HttpRequestMessage(HttpMethod.Post, owners.Destination("ai-service", "internal/ai/engagement/analyze"));
        request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owners.Token("ai-service", tenant, "ai.engagement.analyze"));
        request.Headers.Add("X-Correlation-Id", requestId.ToString("D"));
        request.Headers.Add("Idempotency-Key", $"engagement:{requestId:D}");
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.Content.Headers.ContentType?.MediaType == "application/json", "AI_DEPENDENCY_UNAVAILABLE", InsightsFailureKind.Unavailable);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[4096]; int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 65536, "AI_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
                buffer.Write(block, 0, read);
            }
            if (!response.IsSuccessStatusCode)
            {
                using var problem = JsonDocument.Parse(buffer.ToArray());
                var code = problem.RootElement.ValueKind == JsonValueKind.Object &&
                    problem.RootElement.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString() : null;
                throw DependencyFailure(code);
            }
            var result = JsonSerializer.Deserialize<EngagementNarrativeView>(buffer.ToArray(), Json);
            ReportingRules.Require(result is not null && result.AnalysisId != Guid.Empty && result.EngagementLevel is "LOW" or "MEDIUM" or "HIGH" or "UNKNOWN"
                && !string.IsNullOrWhiteSpace(result.RationaleText) && result.RationaleText.Length <= 8000, "AI_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
            ReportingRules.Require(result!.Assessment is not null,"AI_ENGAGEMENT_INVALID_RESPONSE",InsightsFailureKind.BadDependency);
            var evidence=MemberAssessmentContract.Facts(preparation);
            ReportingRules.Require(evidence.TenantId==tenant && evidence.CompanyId==company,"AI_SCOPE_MISMATCH",InsightsFailureKind.Unavailable);
            MemberAssessmentContract.Validate(result.Assessment!);
            return result with { EngagementLevel="UNKNOWN", RationaleText=string.Join("\n",result.Assessment!.SuggestedActions), Facts=evidence };
        }
        catch (HttpRequestException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (IOException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "AI_CONTRACT_INVALID"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(InsightsFailureKind.Timeout, "AI_DEPENDENCY_TIMEOUT"); }
    }

    // Only public codes cross the boundary; never forward provider messages or bodies.
    private static InsightsFailure DependencyFailure(string? code) => code switch
    {
        "AI_CONTEXT_NOT_FOUND" or "AI_ANALYSIS_LIMIT_REACHED" => new(InsightsFailureKind.Unprocessable, code),
        "AI_ENTITLEMENT_DENIED" => new(InsightsFailureKind.Forbidden, code),
        "AI_PROVIDER_TIMEOUT" => new(InsightsFailureKind.Timeout, code),
        "AI_PROVIDER_INVALID_RESPONSE" or "AI_ENGAGEMENT_INVALID_RESPONSE" => new(InsightsFailureKind.BadDependency, code),
        "AI_MODEL_NOT_CONFIGURED" or "AI_PROVIDER_UNAVAILABLE" or "AI_PROVIDER_REJECTED" or
            "AI_BUSY" or "AI_CONTEXT_PERSISTENCE_UNAVAILABLE" => new(InsightsFailureKind.Unavailable, code),
        _ => new(InsightsFailureKind.Unavailable, "AI_DEPENDENCY_UNAVAILABLE")
    };
}
