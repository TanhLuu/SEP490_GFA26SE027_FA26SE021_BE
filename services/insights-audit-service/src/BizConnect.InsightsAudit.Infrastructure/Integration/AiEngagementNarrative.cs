using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;

namespace BizConnect.InsightsAudit.Infrastructure.Integration;

public sealed class AiEngagementNarrative(HttpClient http, OwnerProjectionSync owners, IEngagementRiskSnapshot risks) : IEngagementNarrative
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public async Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
        => await AnalyzePreparedAsync(tenant, company, requestId, await PrepareAsync(tenant, company, requestId, ct), ct);

    public async Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
    {
        // Explain the stored result the administrator is looking at, never a fresh recalculation: a policy change
        // since the last run would otherwise make the explanation quote a score that is not on the screen.
        var risk = await risks.CurrentAsync(tenant, company, ct);
        ReportingRules.Require(risk is { Score: not null } && risk.RiskLevel is "LOW" or "MEDIUM" or "HIGH", "ENGAGEMENT_DATA_INSUFFICIENT", 422);
        var level = risk!.RiskLevel switch { "LOW" => "HIGH", "MEDIUM" => "MEDIUM", _ => "LOW" };
        var summary = JsonSerializer.Serialize(new { company_id = company, membership_id = risk.MembershipId,
            activity_score = risk.Score, activity_level = level,
            earned_points = Math.Round(risk.Score!.Value * risk.AvailablePoints / 100m, 2), applicable_points = risk.AvailablePoints,
            window_days = risk.WindowDays, evidence = risk.ExplanationSummary,
            contributions = risk.ContributionsJson is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(risk.ContributionsJson) });
        ReportingRules.Require(System.Text.Encoding.UTF8.GetByteCount(summary) <= 16384, "AI_CONTRACT_INVALID", 503);
        return new(summary, Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(summary))).ToLowerInvariant(), level);
    }

    public async Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct)
    {
        var body = new { tenant_id = tenant, retrieval_query = "association company membership",
            external_source_ids = new[] { company.ToString("D"), tenant.ToString("D") },
            source_types = new[] { "ASSOCIATION_PROFILE", "COMPANY_PUBLIC_PROFILE" }, top_k = 5,
            subject_type = "COMPANY", external_subject_id = company.ToString("D"),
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
            ReportingRules.Require(response.Content.Headers.ContentType?.MediaType == "application/json", "AI_DEPENDENCY_UNAVAILABLE", 503);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[4096]; int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 65536, "AI_CONTRACT_INVALID", 503);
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
                && !string.IsNullOrWhiteSpace(result.RationaleText) && result.RationaleText.Length <= 8000, "AI_CONTRACT_INVALID", 503);
            ReportingRules.Require(result!.EngagementLevel == preparation.ExpectedLevel, "AI_ENGAGEMENT_INVALID_RESPONSE", 502);
            return result!;
        }
        catch (HttpRequestException) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (IOException) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new InsightsFailure(503, "AI_CONTRACT_INVALID"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(504, "AI_DEPENDENCY_TIMEOUT"); }
    }

    // Only public codes cross the boundary; never forward provider messages or bodies.
    private static InsightsFailure DependencyFailure(string? code) => code switch
    {
        "AI_CONTEXT_NOT_FOUND" or "AI_TOKEN_BUDGET_EXCEEDED" => new(422, code),
        "AI_ENTITLEMENT_DENIED" => new(403, code),
        "AI_PROVIDER_TIMEOUT" => new(504, code),
        "AI_PROVIDER_INVALID_RESPONSE" or "AI_ENGAGEMENT_INVALID_RESPONSE" => new(502, code),
        "AI_MODEL_NOT_CONFIGURED" or "AI_PROVIDER_UNAVAILABLE" or "AI_PROVIDER_REJECTED" or
            "AI_PROVIDER_CAPACITY_EXCEEDED" or "AI_CONTEXT_PERSISTENCE_UNAVAILABLE" => new(503, code),
        _ => new(503, "AI_DEPENDENCY_UNAVAILABLE")
    };
}
