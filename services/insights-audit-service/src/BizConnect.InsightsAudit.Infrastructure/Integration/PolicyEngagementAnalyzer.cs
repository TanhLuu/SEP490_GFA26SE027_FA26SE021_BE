using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;

namespace BizConnect.InsightsAudit.Infrastructure.Integration;

/// <summary>
/// engagement-risk-v3: reads the tenant's effective policy, asks each owner service that measures one of its
/// signals for this company's counts over the policy window, and lets the AI service score them with that policy.
/// Fails closed: an unavailable owner never yields a partial score.
/// </summary>
public sealed class PolicyEngagementAnalyzer(HttpClient http, OwnerProjectionSync owners, IEngagementPolicyStore policies, TimeProvider clock, IInsightsPackagePolicy? access = null) : IEngagementAnalyzer
{
    private const string Membership = "company-membership-service";
    private const string Version = "engagement-risk-v3";
    private sealed record SourceSignals(Guid TenantId, Guid CompanyId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd,
        DateTimeOffset CapturedAt, Dictionary<string, decimal> Signals, Guid? MembershipId,
        Dictionary<string, bool>? Availability = null, MembershipRenewalFact? Renewal = null, MembershipPeriod[]? MembershipPeriods = null, Dictionary<string, decimal>? OpportunityCounts = null);
    private sealed record MembershipPeriod(DateTimeOffset Start, DateTimeOffset End, Guid PackageId);
    private sealed record Contribution([property: JsonRequired] string Code, [property: JsonRequired] decimal Value, [property: JsonRequired] decimal Points, [property: JsonRequired] bool Available);
    private sealed record Result(
        [property: JsonPropertyName("tenant_id"), JsonRequired] Guid Tenant,
        [property: JsonPropertyName("company_id"), JsonRequired] Guid Company,
        [property: JsonPropertyName("membership_id"), JsonRequired] Guid Membership,
        [property: JsonPropertyName("score"), JsonRequired] decimal? Score,
        [property: JsonPropertyName("available_points"), JsonRequired] decimal AvailablePoints,
        [property: JsonPropertyName("risk_level"), JsonRequired] string Risk,
        [property: JsonPropertyName("explanation_summary"), JsonRequired] string Explanation,
        [property: JsonPropertyName("calculated_at"), JsonRequired] DateTimeOffset At,
        [property: JsonPropertyName("calculation_version"), JsonRequired] string Version,
        [property: JsonPropertyName("analysis_id"), JsonRequired] Guid Id,
        [property: JsonPropertyName("duplicate"), JsonRequired] bool Duplicate,
        [property: JsonPropertyName("contributions"), JsonRequired] Contribution[] Contributions,
        [property: JsonPropertyName("risk_probability")] decimal? RiskProbability = null,
        [property: JsonPropertyName("model_version")] string? ModelVersion = null,
        [property: JsonPropertyName("model_status")] string? ModelStatus = null);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 8 };

    public async Task<AiRiskFact> AnalyzeAsync(Guid tenant, Guid company, Guid correlation, CancellationToken ct)
    {
        var policy = await policies.EffectiveAsync(tenant, ct);
        ReportingRules.Require(policy.Signals.Count > 0, "ENGAGEMENT_POLICY_EMPTY", 409);
        var now = clock.GetUtcNow();
        var end = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerSecond, TimeSpan.Zero);
        var start = end.AddDays(-policy.WindowDays);
        string Window(string producer) => "api/internal/insights/engagement-signals/" + company.ToString("D") + "?tenantId=" + tenant.ToString("D") +
            "&start=" + Uri.EscapeDataString(start.ToString("O", CultureInfo.InvariantCulture)) +
            "&end=" + Uri.EscapeDataString(end.ToString("O", CultureInfo.InvariantCulture)) +
            (producer == Membership ? "&expiringWithinDays=" + policy.ExpiringWithinDays.ToString(CultureInfo.InvariantCulture) : "");

        // Membership proves the subject and owns package eligibility before other owners are queried.
        var member = await owners.GetAsync<SourceSignals>(Membership, tenant, Window(Membership), correlation, ct);
        Validate(member);
        ReportingRules.Require(member.MembershipId is { } id && id != Guid.Empty && member.Renewal is not null &&
            member.Renewal.Status is "ACTIVE" or "EXPIRING" or "EXPIRED" or "NONE" && member.Availability is not null &&
            member.MembershipPeriods is { Length: <= 64 } &&
            member.MembershipPeriods.All(p => p is not null && p.PackageId != Guid.Empty && p.Start.Offset == TimeSpan.Zero && p.End.Offset == TimeSpan.Zero && p.Start >= start && p.End <= end && p.Start < p.End), "SOURCE_CONTRACT_INVALID", 503);
        var membership = member.MembershipId!.Value;
        var producers = policy.Signals.Select(x => x.SourceService).Distinct(StringComparer.Ordinal).ToArray();
        string SourceWindow(string producer) => Window(producer) + (producer == "community-event-service"
            ? "&membershipId=" + membership.ToString("D") + "&membershipPeriods=" + Uri.EscapeDataString(JsonSerializer.Serialize(member.MembershipPeriods, Json)) : "");
        var replies = await Task.WhenAll(producers.Select(p => owners.GetAsync<SourceSignals>(p, tenant, SourceWindow(p), correlation, ct)));
        var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var available = new Dictionary<string, bool>(StringComparer.Ordinal);
        var caps = policy.Signals.ToDictionary(s => s.Code, s => s.Cap, StringComparer.Ordinal);
        foreach (var (producer, reply) in producers.Zip(replies))
        {
            Validate(reply);
            foreach (var signal in policy.Signals.Where(x => x.SourceService == producer))
            {
                // A missing measurement is a contract failure, never an invented zero.
                ReportingRules.Require(reply.Signals.TryGetValue(signal.Code, out var value), "SOURCE_CONTRACT_INVALID", 503);
                values[signal.Code] = value;
                ReportingRules.Require(signal.Code == "OWNER_SIGNED_IN" || member.Availability!.ContainsKey(signal.Code), "SOURCE_CONTRACT_INVALID", 503);
                var applicable = signal.Code == "OWNER_SIGNED_IN" || member.Availability![signal.Code];
                if (producer == "community-event-service")
                {
                    ReportingRules.Require(reply.Availability?.ContainsKey(signal.Code) == true && reply.OpportunityCounts?.ContainsKey(signal.Code) == true,
                        "SOURCE_CONTRACT_INVALID", 503);
                    var opportunities = reply.OpportunityCounts![signal.Code];
                    ReportingRules.Require(opportunities >= value && opportunities <= 1000000 && opportunities == decimal.Truncate(opportunities) && reply.Availability![signal.Code] == (opportunities > 0), "SOURCE_CONTRACT_INVALID", 503);
                    applicable &= reply.Availability![signal.Code];
                    caps[signal.Code] = Math.Min(signal.Cap, Math.Max(value, opportunities));
                }
                available[signal.Code] = value > 0 || applicable;
            }
        }
        if (access is not null)
        {
            async Task<bool> Enabled(string capability)
            {
                try { await access.RequireAsync(tenant, capability, ct); return true; }
                catch (InsightsFailure error) when (error.Status == 403 && error.Code == "PACKAGE_CAPABILITY_DISABLED") { return false; }
            }
            var b2b = await Enabled("B2B_NETWORKING");
            foreach (var code in new[] { "B2B_POSTS_PUBLISHED", "B2B_CONNECTIONS_MADE" }.Where(values.ContainsKey))
                available[code] &= b2b || values[code] > 0;
            if (values.ContainsKey("EVENTS_ATTENDED")) available["EVENTS_ATTENDED"] &= await Enabled("EVENT_CREATION") || values["EVENTS_ATTENDED"] > 0;
            if (values.ContainsKey("COMMUNITY_PARTICIPATIONS"))
            {
                var survey = await Enabled("SURVEYS"); var vote = await Enabled("VOTING");
                available["COMMUNITY_PARTICIPATIONS"] &= survey || vote || values["COMMUNITY_PARTICIPATIONS"] > 0;
            }
        }
        void Validate(SourceSignals reply) => ReportingRules.Require(reply is not null && reply.TenantId == tenant && reply.CompanyId == company &&
            reply.WindowStart == start && reply.WindowEnd == end && reply.CapturedAt >= end.AddSeconds(-30) &&
            reply.CapturedAt <= clock.GetUtcNow().AddSeconds(15) && reply.Signals is { Count: <= 64 } &&
            reply.Signals.Values.All(v => v is >= 0 and <= 1000000 && v == decimal.Truncate(v)), "SOURCE_CONTRACT_INVALID", 503);

        var body = new
        {
            tenant_id = tenant, company_id = company, membership_id = membership, window_start = start, window_end = end,
            captured_at = replies.Append(member).Min(x => x.CapturedAt) < end ? end : replies.Append(member).Min(x => x.CapturedAt),
            policy_version = policy.PolicyVersion, base_score = policy.BaseScore, low_threshold = policy.LowThreshold, medium_threshold = policy.MediumThreshold,
            membership_ends_at = member.Renewal!.EndsAt?.ToUniversalTime(), membership_already_renewed = member.Renewal.Renewed,
            signals = policy.Signals.Select(s => new { code = s.Code, label = s.Name, value = values[s.Code], weight = s.Weight, cap = caps[s.Code] > 0 ? caps[s.Code] : s.Cap, direction = s.Direction, available = available[s.Code] }).ToArray()
        };
        var idempotency = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body))).ToLowerInvariant();
        using var request = new HttpRequestMessage(HttpMethod.Post, owners.Destination("ai-service", "internal/ai/engagement/risk/v2")) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owners.Token("ai-service", tenant, "ai.engagement.analyze"));
        request.Headers.Add("X-Correlation-Id", correlation.ToString("D"));
        request.Headers.Add("Idempotency-Key", idempotency);
        Result result;
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json", "AI_DEPENDENCY_UNAVAILABLE", 503);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[4096]; int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 65536, "AI_CONTRACT_INVALID", 503);
                buffer.Write(block, 0, read);
            }
            result = JsonSerializer.Deserialize<Result>(buffer.ToArray(), Json) ?? throw new InsightsFailure(503, "AI_CONTRACT_INVALID");
        }
        catch (IOException) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (HttpRequestException) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new InsightsFailure(503, "AI_CONTRACT_INVALID"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }

        ReportingRules.Require(result.Tenant == tenant && result.Company == company && result.Membership == membership && result.Id != Guid.Empty &&
            result.Version == Version && (result.Score is >= 0 and <= 100 && result.Risk is "LOW" or "MEDIUM" or "HIGH" || result.Score is null && result.Risk == "UNKNOWN") && result.AvailablePoints >= 0 &&
            result.Explanation is { Length: > 0 and <= 512 } && result.At.Offset == TimeSpan.Zero && result.At >= end &&
            result.At <= clock.GetUtcNow().AddSeconds(15) &&
            result.Contributions is { Length: > 0 } && result.Contributions.All(c => c is not null) && result.Contributions.Length == policy.Signals.Count && result.Contributions.Select(c => c.Code).Distinct().Count() == result.Contributions.Length &&
            result.Contributions.All(c => policy.Signals.Any(s => s.Code == c.Code) && c.Value == values[c.Code] && c.Available == available[c.Code] &&
                c.Points == (available[c.Code] ? policy.Signals.Single(s => s.Code == c.Code).Weight * Math.Min(values[c.Code], caps[c.Code]) : 0)) &&
            result.AvailablePoints == policy.Signals.Where(s => available[s.Code]).Sum(s => s.Weight * caps[s.Code]), "AI_CONTRACT_INVALID", 503);
        decimal? expectedScore = result.AvailablePoints > 0 && policy.Signals.Any(s => available[s.Code] && s.Code != "OWNER_SIGNED_IN")
            ? decimal.Round(result.Contributions.Sum(c => c.Points) / result.AvailablePoints * 100, 2) : null;
        var expectedRisk = expectedScore is null ? "UNKNOWN" : expectedScore >= policy.LowThreshold ? "LOW"
            : expectedScore >= policy.MediumThreshold ? "MEDIUM" : "HIGH";
        ReportingRules.Require(result.Score == expectedScore && result.Risk == expectedRisk, "AI_CONTRACT_INVALID", 503);
        ReportingRules.Require(EngagementMlRules.Valid(result.RiskProbability, result.ModelVersion, result.ModelStatus), "AI_CONTRACT_INVALID", 503);
        var contributions = JsonSerializer.Serialize(result.Contributions.Select(c => new { code = c.Code, value = c.Value, points = c.Points, available = c.Available }));
        return new(tenant, company, membership, result.Score, result.Risk, result.Explanation, result.At,
            new RiskPolicyFact(policy.PolicyVersion, policy.WindowDays, policy.LowThreshold, policy.MediumThreshold, contributions, result.AvailablePoints), member.Renewal,
            result.RiskProbability, result.ModelVersion, result.ModelStatus);
    }
}
