using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.Http;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.Contracts.Insights.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed record EvidencePage(IReadOnlyList<OwnerEvidence> Items, Guid? Next);

public sealed class OwnerProjectionSync(HttpClient http, IConfiguration config, IAuditStore audit, TimeProvider clock)
{
    /// <summary>Evidence of one association, read with that association's token.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Channels = new Dictionary<string, string[]>
    {
        ["iam-service"] = ["outbox"],
        ["company-membership-service"] = ["membership-history", "admin-history"],
        ["community-event-service"] = ["event-created", "attendance", "admin-history"],
        ["b2b-networking-service"] = ["connection-history", "meeting-history"],
        ["billing-payment-service"] = ["invoice-history", "payout-review"],
        ["platform-tenant-service"] = ["tenant-history"]
    };

    /// <summary>
    /// Platform-wide evidence, read with the platform token: security, association lifecycle and the Super Admin's
    /// changes to shared catalogues and settings (plans, AI, units, product categories, industries).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> PlatformChannels = new Dictionary<string, string[]>
    {
        ["iam-service"] = ["outbox"],
        ["platform-tenant-service"] = ["tenant-history", "admin-history"],
        ["b2b-networking-service"] = ["admin-history"],
        ["company-membership-service"] = ["admin-history"]
    };

    private static IReadOnlyDictionary<string, string[]> ChannelsFor(Guid? tenant) => tenant is null ? PlatformChannels : Channels;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) }, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };

    internal Uri DestinationRoot(string producer)
    {
        var prefix = "OwnerSync:" + producer + ":";
        ReportingRules.Require(TrustedEndpoint.TryResolve(config[prefix + "BaseUrl"], config[prefix + "AllowedAuthority"], new TrustedEndpointOptions
        {
            AllowLocalHttp = config["OwnerSync:AllowLocalHttp"] == "true",
            IsDevelopment = config["ASPNETCORE_ENVIRONMENT"] == "Development",
            LocalHosts = [producer]
        }, out var root), "SOURCE_TRANSPORT_NOT_CONFIGURED", InsightsFailureKind.Unavailable);
        return root;
    }

    internal Uri Destination(string producer, string path) => new(DestinationRoot(producer), path);

    internal string Token(string producer, Guid? tenant, string scope = "insights.read")
    {
        var issuer = config["OwnerSync:Issuer"]; var kid = config["OwnerSync:KeyId"]; var path = config["OwnerSync:PrivateKeyPath"];
        ReportingRules.Require(!string.IsNullOrWhiteSpace(issuer) && !string.IsNullOrWhiteSpace(kid) && !string.IsNullOrWhiteSpace(path), "SOURCE_SIGNING_NOT_CONFIGURED", InsightsFailureKind.Unavailable);
        var rsa = SigningKey.Get(path!);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        // One RSA instance is shared by every request: signing is serialized (about a millisecond each).
        lock (rsa)
        {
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
    }

    internal async Task<T> GetAsync<T>(string producer, Guid? tenant, string path, Guid correlation, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Destination(producer, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(producer, tenant));
        request.Headers.Add("X-Correlation-Id", correlation.ToString("D"));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            ReportingRules.Require(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/json", "SOURCE_DEPENDENCY_UNAVAILABLE", InsightsFailureKind.Unavailable);
            ReportingRules.Require(response.Content.Headers.ContentLength is null or <= 524288, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[8192];
            int read;
            while ((read = await source.ReadAsync(block, ct)) > 0)
            {
                ReportingRules.Require(buffer.Length + read <= 524288, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
                buffer.Write(block, 0, read);
            }
            return JsonSerializer.Deserialize<T>(buffer.ToArray(), Json) ?? throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_CONTRACT_INVALID");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_DEPENDENCY_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_DEPENDENCY_UNAVAILABLE"); }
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
        catch (RpcException error) { throw new InsightsFailure(error.StatusCode == StatusCode.Unauthenticated ? InsightsFailureKind.Unauthenticated : error.StatusCode == StatusCode.PermissionDenied ? InsightsFailureKind.Forbidden : InsightsFailureKind.Unavailable, "GRPC_AUTHORITY_REJECTED"); }
    }

    public async Task<int> SyncEvidenceAsync(string producer, Guid? tenant, int maxPages, CancellationToken ct,
        Action<Guid>? observeTenant = null)
    {
        ReportingRules.Require(ChannelsFor(tenant).ContainsKey(producer) && maxPages is >= 1 and <= 10000, "INVALID_SYNC_SOURCE");
        ReportingRules.Require(tenant != Guid.Empty, "TENANT_SCOPE_REQUIRED");
        var correlation = Guid.NewGuid();
        var evidence = 0;
        foreach (var channel in ChannelsFor(tenant)[producer])
        {
            Guid? after = null;
            var complete = false;
            var visited = new HashSet<Guid>();
            for (var page = 0; page < maxPages; page++)
            {
                var batch = await GetEvidenceGrpcAsync(producer, tenant, channel, after, 100, correlation, ct);
                ReportingRules.Require(batch.Items.Count <= 100, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
                foreach (var item in batch.Items)
                {
                    ReportingRules.Require(item.Producer == producer && (item.TenantId == tenant || tenant is null && producer == "platform-tenant-service" && channel == "tenant-history") && (producer == "iam-service" || item.EventType == producer + "." + channel + ".v1"), "SOURCE_SCOPE_MISMATCH", InsightsFailureKind.Unavailable);
                }
                evidence += await audit.IngestBatchAsync(batch.Items, ct);
                foreach (var item in batch.Items)
                    if (item.TenantId is { } ownerTenant) observeTenant?.Invoke(ownerTenant);
                if (batch.Next is null) { complete = true; break; }
                ReportingRules.Require(batch.Next != Guid.Empty && visited.Add(batch.Next.Value), "SOURCE_CURSOR_INVALID", InsightsFailureKind.Unavailable);
                after = batch.Next;
            }
            ReportingRules.Require(complete, "SOURCE_SCAN_INCOMPLETE", InsightsFailureKind.Unavailable); // Never announce success for truncated coverage.
        }
        return evidence;
    }
}
