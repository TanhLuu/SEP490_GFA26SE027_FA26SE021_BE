using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.Contracts.Insights.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed record EvidencePage(IReadOnlyList<OwnerEvidence> Items, Guid? Next);
public sealed record SyncResult(int Snapshots, int Evidence);

public sealed class OwnerProjectionSync(HttpClient http, IConfiguration config, IAuditStore audit, IReportStore reports, TimeProvider clock)
{
    public static readonly IReadOnlyDictionary<string, string[]> Channels = new Dictionary<string, string[]>
    {
        ["iam-service"] = ["outbox"],
        ["company-membership-service"] = ["membership-history"],
        ["community-event-service"] = ["event-created", "attendance"],
        ["b2b-networking-service"] = ["connection-history", "meeting-history"],
        ["billing-payment-service"] = ["invoice-history"],
        ["platform-tenant-service"] = ["tenant-history"]
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) }, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };

    internal Uri DestinationRoot(string producer)
    {
        var prefix = "OwnerSync:" + producer + ":";
        var local = config["OwnerSync:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        ReportingRules.Require(Uri.TryCreate(config[prefix + "BaseUrl"], UriKind.Absolute, out var root) && root.AbsolutePath == "/" && root.UserInfo.Length == 0 && root.Query.Length == 0 && root.Fragment.Length == 0 &&
            string.Equals(root.Authority, config[prefix + "AllowedAuthority"], StringComparison.OrdinalIgnoreCase) &&
            (root.Scheme == "https" || local && root.Scheme == "http" && (root.IsLoopback || root.Host == producer)), "SOURCE_TRANSPORT_NOT_CONFIGURED", 503);
        return root!;
    }

    internal Uri Destination(string producer, string path) => new(DestinationRoot(producer), path);

    internal string Token(string producer, Guid? tenant, string scope = "insights.read")
    {
        var issuer = config["OwnerSync:Issuer"]; var kid = config["OwnerSync:KeyId"]; var path = config["OwnerSync:PrivateKeyPath"];
        ReportingRules.Require(!string.IsNullOrWhiteSpace(issuer) && !string.IsNullOrWhiteSpace(kid) && !string.IsNullOrWhiteSpace(path), "SOURCE_SIGNING_NOT_CONFIGURED", 503);
        using var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(path!));
            ReportingRules.Require(rsa.KeySize >= 2048, "SOURCE_SIGNING_NOT_CONFIGURED", 503);
            rsa.ExportParameters(true);
        }
        catch (Exception e) when (e is IOException or ArgumentException or CryptographicException) { throw new InsightsFailure(503, "SOURCE_SIGNING_NOT_CONFIGURED"); }
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = producer,
            SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                { "sub", "insights-audit-service" },
                { "service", "insights-audit-service" },
                { "scope", scope },
                { "tenant", tenant?.ToString("D") ?? "PLATFORM" },
                { "jti", Guid.NewGuid().ToString("D") },
                { "iat", now },
                { "nbf", now },
                { "exp", now + 120 }
            }
        });
    }

    internal async Task<T> GetAsync<T>(string producer, Guid? tenant, string path, Guid correlation, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Destination(producer, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(producer, tenant));
        request.Headers.Add("X-Correlation-Id", correlation.ToString("D"));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json", "SOURCE_DEPENDENCY_UNAVAILABLE", 503);
            ReportingRules.Require(response.Content.Headers.ContentLength is null or <= 524288, "SOURCE_CONTRACT_INVALID", 503);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 524288, "SOURCE_CONTRACT_INVALID", 503);
                buffer.Write(block, 0, read);
            }
            return JsonSerializer.Deserialize<T>(buffer.ToArray(), Json) ?? throw new InsightsFailure(503, "SOURCE_CONTRACT_INVALID");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException) { throw new InsightsFailure(503, "SOURCE_DEPENDENCY_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(503, "SOURCE_DEPENDENCY_UNAVAILABLE"); }
    }

    internal async Task<OwnerMetric[]> GetSnapshotsGrpcAsync(string producer, Guid tenant, DateTimeOffset day, Guid correlation, CancellationToken ct)
    {
        try
        {
            var root = DestinationRoot(producer);
            using var channel = GrpcChannel.ForAddress(root, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new InsightsSyncService.InsightsSyncServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", "Bearer " + Token(producer, tenant) },
                { "x-correlation-id", correlation.ToString("D") }
            };

            var req = new GetDailySnapshotsRequest
            {
                TenantId = tenant.ToString("D"),
                Start = day.ToString("O", CultureInfo.InvariantCulture),
                End = day.AddDays(1).ToString("O", CultureInfo.InvariantCulture)
            };

            var res = await grpcClient.GetDailySnapshotsAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            return res.Metrics.Select(m => new OwnerMetric(
                m.Producer,
                m.Code,
                Guid.Parse(m.TenantId),
                m.DimensionType,
                string.IsNullOrWhiteSpace(m.DimensionId) ? null : Guid.Parse(m.DimensionId),
                string.IsNullOrEmpty(m.DimensionLabel) ? null : m.DimensionLabel,
                decimal.Parse(m.Value, CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(m.PeriodStart, CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(m.PeriodEnd, CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(m.CapturedAt, CultureInfo.InvariantCulture)
            )).ToArray();
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            var path = "api/internal/insights/snapshot?tenantId=" + tenant.ToString("D") + "&start=" + Uri.EscapeDataString(day.ToString("O", CultureInfo.InvariantCulture)) + "&end=" + Uri.EscapeDataString(day.AddDays(1).ToString("O", CultureInfo.InvariantCulture));
            return await GetAsync<OwnerMetric[]>(producer, tenant, path, correlation, ct);
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? 401 : error.StatusCode == StatusCode.PermissionDenied ? 403 : 503, "GRPC_AUTHORITY_REJECTED"); }
    }

    internal async Task<EvidencePage> GetEvidenceGrpcAsync(string producer, Guid? tenant, string channelName, Guid? after, int size, Guid correlation, CancellationToken ct)
    {
        try
        {
            var root = DestinationRoot(producer);
            using var channel = GrpcChannel.ForAddress(root, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new InsightsSyncService.InsightsSyncServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", "Bearer " + Token(producer, tenant) },
                { "x-correlation-id", correlation.ToString("D") }
            };

            var req = new GetEvidencePageRequest
            {
                TenantId = tenant?.ToString("D") ?? "PLATFORM",
                Channel = channelName,
                After = after?.ToString("D") ?? string.Empty,
                Size = size
            };

            var res = await grpcClient.GetEvidencePageAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            var items = res.Items.Select(item => new OwnerEvidence(
                Guid.Parse(item.EventId),
                item.Producer,
                item.EventType,
                item.PayloadVersion,
                string.IsNullOrWhiteSpace(item.TenantId) ? null : Guid.Parse(item.TenantId),
                item.Category,
                item.Action,
                item.ResourceType,
                string.IsNullOrWhiteSpace(item.ResourceId) ? null : Guid.Parse(item.ResourceId),
                item.Result,
                string.IsNullOrWhiteSpace(item.ActorId) ? null : Guid.Parse(item.ActorId),
                string.IsNullOrWhiteSpace(item.CorrelationId) ? null : Guid.Parse(item.CorrelationId),
                DateTimeOffset.Parse(item.OccurredAt, CultureInfo.InvariantCulture),
                string.IsNullOrEmpty(item.IpAddress) ? null : item.IpAddress
            )).ToArray();

            Guid? next = string.IsNullOrWhiteSpace(res.Next) ? null : Guid.Parse(res.Next);
            return new EvidencePage(items, next);
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            var scope = tenant is null ? "" : "tenantId=" + tenant.Value.ToString("D") + "&";
            var path = "api/internal/insights/evidence?" + scope + "channel=" + channelName + "&size=100" + (after is null ? "" : "&after=" + after.Value.ToString("D"));
            return await GetAsync<EvidencePage>(producer, tenant, path, correlation, ct);
        }
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? 401 : error.StatusCode == StatusCode.PermissionDenied ? 403 : 503, "GRPC_AUTHORITY_REJECTED"); }
    }

    public async Task<SyncResult> RunAsync(string producer, Guid? tenant, DateTimeOffset start, DateTimeOffset end, int maxPages, CancellationToken ct)
    {
        ReportingRules.Require(Channels.ContainsKey(producer) && maxPages is >= 1 and <= 10000, "INVALID_SYNC_SOURCE");
        ReportingRules.Period(start, end);
        ReportingRules.Require(BizConnect.Time.VietnamTime.IsDayStart(start) && BizConnect.Time.VietnamTime.IsDayStart(end) && tenant != Guid.Empty);
        ReportingRules.Require(tenant is not null || producer is "platform-tenant-service" or "iam-service", "TENANT_SCOPE_REQUIRED");
        // Audit evidence is independent of daily statistics. A metric outage must not lose audit freshness.
        var evidence = await SyncEvidenceAsync(producer, tenant, maxPages, ct);
        var snapshots = tenant is { } scope && ReportingCatalog.SnapshotProducers.Contains(producer)
            ? await SyncSnapshotsAsync(producer, scope, start, end, ct) : 0;
        return new(snapshots, evidence);
    }

    public async Task<int> SyncSnapshotsAsync(string producer, Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        ReportingRules.Require(ReportingCatalog.SnapshotProducers.Contains(producer), "INVALID_SYNC_SOURCE");
        ReportingRules.Period(start, end);
        ReportingRules.Require(BizConnect.Time.VietnamTime.IsDayStart(start) && BizConnect.Time.VietnamTime.IsDayStart(end) && tenant != Guid.Empty);
        var correlation = Guid.NewGuid();
        var snapshots = 0;

        for (var day = start; day < end; day = day.AddDays(1))
        {
            var metrics = await GetSnapshotsGrpcAsync(producer, tenant, day, correlation, ct);
            ReportingRules.Require(metrics.Length <= 120, "SOURCE_CONTRACT_INVALID", 503);
            foreach (var metric in metrics)
            {
                ReportingRules.Require(metric.Producer == producer && metric.TenantId == tenant && metric.PeriodStart == day && metric.PeriodEnd == day.AddDays(1), "SOURCE_SCOPE_MISMATCH", 503);
                await reports.CaptureAsync(metric, ct);
                snapshots++;
            }
        }

        return snapshots;
    }

    public async Task<int> SyncEvidenceAsync(string producer, Guid? tenant, int maxPages, CancellationToken ct,
        Action<Guid>? observeTenant = null)
    {
        ReportingRules.Require(Channels.ContainsKey(producer) && maxPages is >= 1 and <= 10000, "INVALID_SYNC_SOURCE");
        ReportingRules.Require(tenant != Guid.Empty && (tenant is not null || producer is "platform-tenant-service" or "iam-service"), "TENANT_SCOPE_REQUIRED");
        var correlation = Guid.NewGuid();
        var evidence = 0;
        foreach (var channel in Channels[producer])
        {
            Guid? after = null;
            var complete = false;
            var visited = new HashSet<Guid>();
            for (var page = 0; page < maxPages; page++)
            {
                var batch = await GetEvidenceGrpcAsync(producer, tenant, channel, after, 100, correlation, ct);
                ReportingRules.Require(batch.Items.Count <= 100, "SOURCE_CONTRACT_INVALID", 503);
                foreach (var item in batch.Items)
                {
                    ReportingRules.Require(item.Producer == producer && (item.TenantId == tenant || tenant is null && producer == "platform-tenant-service") && (producer == "iam-service" || item.EventType == producer + "." + channel + ".v1"), "SOURCE_SCOPE_MISMATCH", 503);
                    if (await audit.IngestAsync(item, ct)) evidence++;
                    if (item.TenantId is { } ownerTenant) observeTenant?.Invoke(ownerTenant);
                }
                if (batch.Next is null) { complete = true; break; }
                ReportingRules.Require(batch.Next != Guid.Empty && visited.Add(batch.Next.Value), "SOURCE_CURSOR_INVALID", 503);
                after = batch.Next;
            }
            ReportingRules.Require(complete, "SOURCE_SCAN_INCOMPLETE", 503); // Never announce success for truncated coverage.
        }
        return evidence;
    }
}
