using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.InsightsAudit.Infrastructure.Integration;

public sealed class AiEngagementAnalyzer(HttpClient http, OwnerProjectionSync owners, TimeProvider clock) : IEngagementAnalyzer
{
    private sealed record Membership([property: JsonRequired] Guid TenantId, [property: JsonRequired] Guid CompanyId, [property: JsonRequired] Guid MembershipId, [property: JsonRequired] bool MembershipActive, [property: JsonRequired] DateTimeOffset CapturedAt);
    private sealed record Activity([property: JsonRequired] Guid TenantId, [property: JsonRequired] Guid CompanyId, [property: JsonRequired] int AttendedEvents, [property: JsonRequired] int RespondedSurveys, [property: JsonRequired] DateTimeOffset WindowStart, [property: JsonRequired] DateTimeOffset WindowEnd, [property: JsonRequired] DateTimeOffset CapturedAt);
    private sealed record Result(
        [property: JsonPropertyName("tenant_id"), JsonRequired] Guid Tenant,
        [property: JsonPropertyName("company_id"), JsonRequired] Guid Company,
        [property: JsonPropertyName("membership_id"), JsonRequired] Guid Membership,
        [property: JsonPropertyName("score"), JsonRequired] decimal Score,
        [property: JsonPropertyName("risk_level"), JsonRequired] string Risk,
        [property: JsonPropertyName("explanation_summary"), JsonRequired] string Explanation,
        [property: JsonPropertyName("calculated_at"), JsonRequired] DateTimeOffset At,
        [property: JsonPropertyName("calculation_version"), JsonRequired] string Version,
        [property: JsonPropertyName("analysis_id"), JsonRequired] Guid Id,
        [property: JsonPropertyName("duplicate"), JsonRequired] bool Duplicate);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 8 };

    public async Task<AiRiskFact> AnalyzeAsync(Guid tenant, Guid company, Guid correlation, CancellationToken ct)
    {
        var end = clock.GetUtcNow();
        var start = end.AddDays(-30);

        Membership member;
        try
        {
            var root = owners.DestinationRoot("company-membership-service");
            using var channel = GrpcChannel.ForAddress(root, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var client = new BizConnect.Contracts.Company.V1.CompanyEngagementSourceService.CompanyEngagementSourceServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", "Bearer " + owners.Token("company-membership-service", tenant) },
                { "x-correlation-id", correlation.ToString("D") }
            };
            var res = await client.GetEngagementMembershipAsync(new BizConnect.Contracts.Company.V1.GetEngagementMembershipRequest
            {
                TenantId = tenant.ToString("D"),
                CompanyId = company.ToString("D")
            }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            member = new Membership(Guid.Parse(res.TenantId), Guid.Parse(res.CompanyId), Guid.Parse(res.MembershipId), res.MembershipActive, DateTimeOffset.Parse(res.CapturedAt, CultureInfo.InvariantCulture));
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            var path = "api/internal/insights/engagement/" + company.ToString("D") + "?tenantId=" + tenant.ToString("D");
            member = await owners.GetAsync<Membership>("company-membership-service", tenant, path, correlation, ct);
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? 401 : error.StatusCode == StatusCode.PermissionDenied ? 403 : 503, "GRPC_AUTHORITY_REJECTED"); }

        Activity activity;
        try
        {
            var root = owners.DestinationRoot("community-event-service");
            using var channel = GrpcChannel.ForAddress(root, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var client = new BizConnect.Contracts.Community.V1.CommunityEngagementSourceService.CommunityEngagementSourceServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", "Bearer " + owners.Token("community-event-service", tenant) },
                { "x-correlation-id", correlation.ToString("D") }
            };
            var res = await client.GetEngagementActivityAsync(new BizConnect.Contracts.Community.V1.GetEngagementActivityRequest
            {
                TenantId = tenant.ToString("D"),
                CompanyId = company.ToString("D"),
                Start = start.ToString("O", CultureInfo.InvariantCulture),
                End = end.ToString("O", CultureInfo.InvariantCulture)
            }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            activity = new Activity(Guid.Parse(res.TenantId), Guid.Parse(res.CompanyId), res.AttendedEvents, res.RespondedSurveys,
                DateTimeOffset.Parse(res.WindowStart, CultureInfo.InvariantCulture), DateTimeOffset.Parse(res.WindowEnd, CultureInfo.InvariantCulture), DateTimeOffset.Parse(res.CapturedAt, CultureInfo.InvariantCulture));
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            var path = "api/internal/insights/engagement/" + company.ToString("D") + "?tenantId=" + tenant.ToString("D");
            activity = await owners.GetAsync<Activity>("community-event-service", tenant, path + "&start=" + Uri.EscapeDataString(start.ToString("O")) + "&end=" + Uri.EscapeDataString(end.ToString("O")), correlation, ct);
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? 401 : error.StatusCode == StatusCode.PermissionDenied ? 403 : 503, "GRPC_AUTHORITY_REJECTED"); }

        ReportingRules.Require(member.TenantId == tenant && member.CompanyId == company && member.MembershipId != Guid.Empty &&
            activity.TenantId == tenant && activity.CompanyId == company && activity.WindowStart == start && activity.WindowEnd == end &&
            activity.AttendedEvents is >= 0 and <= 1000000 && activity.RespondedSurveys is >= 0 and <= 1000000 &&
            member.CapturedAt >= end && activity.CapturedAt >= end && member.CapturedAt <= clock.GetUtcNow().AddSeconds(15) && activity.CapturedAt <= clock.GetUtcNow().AddSeconds(15), "SOURCE_CONTRACT_INVALID", 503);

        // Strict allowlist. No names, answers, private chat, files or financial fields.
        var body = new
        {
            tenant_id = tenant,
            company_id = company,
            membership_id = member.MembershipId,
            membership_active = member.MembershipActive,
            attended_events = activity.AttendedEvents,
            responded_surveys = activity.RespondedSurveys,
            window_start = start,
            window_end = end,
            membership_captured_at = member.CapturedAt,
            activity_captured_at = activity.CapturedAt
        };

        try
        {
            var root = owners.AiGrpcRoot();
            using var channel = GrpcChannel.ForAddress(root, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var client = new BizConnect.Contracts.Ai.V1.AiInternalService.AiInternalServiceClient(channel);
            var idempotency = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body))).ToLowerInvariant();
            var headers = new Metadata
            {
                { "Authorization", "Bearer " + owners.Token("ai-service", tenant, "ai.engagement.analyze") },
                { "x-correlation-id", correlation.ToString("D") },
                { "idempotency-key", idempotency }
            };
            var res = await client.AnalyzeEngagementRiskAsync(new BizConnect.Contracts.Ai.V1.AnalyzeEngagementRiskRequest
            {
                TenantId = tenant.ToString("D"),
                CompanyId = company.ToString("D"),
                MembershipId = member.MembershipId.ToString("D"),
                MembershipActive = member.MembershipActive,
                AttendedEvents = activity.AttendedEvents,
                RespondedSurveys = activity.RespondedSurveys,
                WindowStart = start.ToString("O"),
                WindowEnd = end.ToString("O"),
                MembershipCapturedAt = member.CapturedAt.ToString("O"),
                ActivityCapturedAt = activity.CapturedAt.ToString("O"),
                CorrelationId = correlation.ToString("D"),
                IdempotencyKey = idempotency
            }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);

            var calculatedAt = DateTimeOffset.Parse(res.CalculatedAt, CultureInfo.InvariantCulture);
            ReportingRules.Require(Guid.Parse(res.TenantId) == tenant && Guid.Parse(res.CompanyId) == company &&
                Guid.Parse(res.MembershipId) == member.MembershipId && Guid.Parse(res.AnalysisId) != Guid.Empty &&
                res.CalculationVersion == "engagement-risk-v1" && (decimal)res.Score is >= 0 and <= 100 &&
                res.RiskLevel is "LOW" or "MEDIUM" or "HIGH" &&
                res.ExplanationSummary is { Length: > 0 and <= 512 } &&
                calculatedAt.Offset == TimeSpan.Zero &&
                calculatedAt > DateTimeOffset.UnixEpoch &&
                calculatedAt <= clock.GetUtcNow().AddSeconds(15), "AI_CONTRACT_INVALID", 503);

            ReportingRules.Require((decimal)res.Score >= 70 ? res.RiskLevel == "LOW" : (decimal)res.Score >= 40 ? res.RiskLevel == "MEDIUM" : res.RiskLevel == "HIGH", "AI_CONTRACT_INVALID", 503);

            return new(tenant, company, member.MembershipId, (decimal)res.Score, res.RiskLevel, res.ExplanationSummary, calculatedAt);
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? 401 : error.StatusCode == StatusCode.PermissionDenied ? 403 : 503, "GRPC_AUTHORITY_REJECTED"); }

        using var request = new HttpRequestMessage(HttpMethod.Post, owners.Destination("ai-service", "internal/ai/engagement/risk")) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", owners.Token("ai-service", tenant, "ai.engagement.analyze"));
        request.Headers.Add("X-Correlation-Id", correlation.ToString("D"));
        request.Headers.Add("Idempotency-Key", Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(body))).ToLowerInvariant());
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json", "AI_DEPENDENCY_UNAVAILABLE", 503);
            ReportingRules.Require(response.Content.Headers.ContentLength is null or <= 8192, "AI_CONTRACT_INVALID", 503);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[1024];
            int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 8192, "AI_CONTRACT_INVALID", 503);
                buffer.Write(block, 0, read);
            }
            var result = JsonSerializer.Deserialize<Result>(buffer.ToArray(), Json) ?? throw new InsightsFailure(503, "AI_CONTRACT_INVALID");
            ReportingRules.Require(result.Tenant == tenant && result.Company == company && result.Membership == member.MembershipId && result.Id != Guid.Empty &&
                result.Version == "engagement-risk-v1" && result.Score is >= 0 and <= 100 && result.Risk is "LOW" or "MEDIUM" or "HIGH" &&
                result.Explanation is { Length: > 0 and <= 512 } && result.At.Offset == TimeSpan.Zero && result.At > DateTimeOffset.UnixEpoch && result.At <= clock.GetUtcNow().AddSeconds(15), "AI_CONTRACT_INVALID", 503);
            ReportingRules.Require(result.Score >= 70 ? result.Risk == "LOW" : result.Score >= 40 ? result.Risk == "MEDIUM" : result.Risk == "HIGH", "AI_CONTRACT_INVALID", 503);
            // Validate contract shape/range; never derive a score from labels or owner data here.
            return new(result.Tenant, result.Company, result.Membership, result.Score, result.Risk, result.Explanation, result.At);
        }
        catch (HttpRequestException) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new InsightsFailure(503, "AI_CONTRACT_INVALID"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(503, "AI_DEPENDENCY_UNAVAILABLE"); }
    }
}
