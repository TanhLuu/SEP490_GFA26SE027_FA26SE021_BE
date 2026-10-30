using System.Text.Json;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using BizConnect.Contracts.Ai.V1;
using BizConnect.PlatformTenant.Application.Tenants;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class AiEntitlementClient(HttpClient client, IConfiguration config, TimeProvider clock,
    BizConnect.PlatformTenant.Application.Abstractions.ITenantRepository? tenants = null) : IAiEntitlementClient
{
    public const string Subject = "platform-tenant-service";

    public async Task SendAsync(AiEntitlementSnapshot snapshot, CancellationToken ct)
    {
        var local = config.GetValue("AiEntitlement:AllowLocalHttp", false) && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config["AiEntitlement:BaseUrl"], UriKind.Absolute, out var uri)
            || !string.Equals(uri.Authority, config["AiEntitlement:AllowedAuthority"], StringComparison.OrdinalIgnoreCase)
            || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0
            || (uri.Scheme != "https" && !(uri.Scheme == "http" && local && (uri.IsLoopback || uri.Host == "ai-service"))))
            throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED");

        var issuer = config["AiServiceAuthentication:Issuer"];
        var audience = config["AiServiceAuthentication:Audience"];
        var kid = config["AiServiceAuthentication:KeyId"];
        var path = config["AiServiceAuthentication:PrivateKeyPath"];
        if (string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 || issuer.Any(char.IsControl)
            || string.IsNullOrWhiteSpace(audience) || audience.Length > 256 || audience.Any(char.IsControl)
            || string.IsNullOrWhiteSpace(kid) || !System.Text.RegularExpressions.Regex.IsMatch(kid, "^[A-Za-z0-9._:-]{1,128}$")
            || string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED");

        try
        {
            using var rsa = RSA.Create();
            var pem = await File.ReadAllTextAsync(path, ct);
            if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal)
                && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
                throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED");
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED");

            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                TokenType = "JWT",
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = Subject,
                    ["service"] = Subject,
                    ["iat"] = now,
                    ["nbf"] = now,
                    ["exp"] = now + 120,
                    ["jti"] = Guid.NewGuid().ToString("D")
                },
                SigningCredentials = new(new RsaSecurityKey(rsa)
                {
                    KeyId = kid,
                    CryptoProviderFactory = new() { CacheSignatureProviders = false }
                }, SecurityAlgorithms.RsaSha256)
            });

            async Task RestAsync(string correlation)
            {
                using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(uri, "/internal/ai/entitlements"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                request.Headers.Add("X-Correlation-Id", correlation);
                request.Content = JsonContent.Create(snapshot, options: new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    // Unset usage limits are omitted, matching the gRPC body (an older package keeps its exact snapshot).
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });
                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) throw new InvalidOperationException("AI_SYNC_REJECTED");
            }
            var correlation = Guid.NewGuid().ToString("D");
            async Task KnowledgeAsync()
            {
                if (tenants is null || snapshot.CapabilityCode != AiEntitlementSync.FeatureCode) return;
                var result = await tenants.GetDetailsAsync(snapshot.TenantId, ct);
                if (result is null) return;
                var tenant = result.Tenant;
                using var knowledge = new HttpRequestMessage(HttpMethod.Put, new Uri(uri, "/internal/ai/association-profiles"));
                knowledge.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                knowledge.Headers.Add("X-Correlation-Id", correlation);
                knowledge.Content = JsonContent.Create(new
                {
                    tenant_id = tenant.TenantId,
                    tenant_version = tenant.Version,
                    profile_version = tenant.Profile?.UpdatedAt.UtcTicks ?? tenant.CreatedAt.UtcTicks,
                    eligible = tenant.Status == BizConnect.PlatformTenant.Domain.Enums.TenantStatus.ACTIVE,
                    display_name = tenant.Profile?.DisplayName ?? tenant.LegalName,
                    description = tenant.Profile?.Description
                });
                using var projected = await client.SendAsync(knowledge, ct);
                if (!projected.IsSuccessStatusCode) throw new InvalidOperationException("AI_SYNC_REJECTED");
            }
            var grpcRoot = config["AiEntitlement:GrpcBaseUrl"];
            if (string.IsNullOrWhiteSpace(grpcRoot)) { await RestAsync(correlation); await KnowledgeAsync(); return; }
            if (!Uri.TryCreate(grpcRoot, UriKind.Absolute, out var grpcUri)
                || !string.Equals(grpcUri.Authority, config["AiEntitlement:AllowedGrpcAuthority"], StringComparison.OrdinalIgnoreCase)
                || grpcUri.AbsolutePath != "/" || grpcUri.UserInfo.Length != 0 || grpcUri.Query.Length != 0 || grpcUri.Fragment.Length != 0
                || (grpcUri.Scheme != "https" && !(grpcUri.Scheme == "http" && local && (grpcUri.IsLoopback || grpcUri.Host == "ai-service"))))
                throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED");
            var channelOptions = new GrpcChannelOptions
            {
                HttpClient = client,
                DisposeHttpClient = false,
                MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576)
            };

            using var channel = GrpcChannel.ForAddress(grpcUri, channelOptions);
            var aiClient = new AiInternalService.AiInternalServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", $"Bearer {token}" },
                { "X-Correlation-Id", correlation }
            };

            var request = new SyncEntitlementsRequest
            {
                TenantId = snapshot.TenantId.ToString("D"),
                CapabilityCode = snapshot.CapabilityCode,
                IsEntitled = snapshot.IsEntitled,
                EffectiveFrom = snapshot.EffectiveFrom.ToString("O"),
                EffectiveUntil = snapshot.EffectiveUntil.ToString("O"),
                SourceSubscriptionId = snapshot.SourceSubscriptionId?.ToString("D") ?? string.Empty,
                SourcePlanVersionId = snapshot.SourcePlanVersionId?.ToString("D") ?? string.Empty,
                SourceRevision = snapshot.SourceRevision,
                SourceEvaluatedAt = snapshot.SourceEvaluatedAt.ToString("O")
            };

            if (snapshot.AiModels is not null)
                request.AiModelsJson = JsonSerializer.Serialize(snapshot.AiModels, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });
            if (snapshot.AiUsageLimits is not null)
                request.AiUsageLimitsJson = JsonSerializer.Serialize(snapshot.AiUsageLimits, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });
            try
            {
                var response = await aiClient.SyncEntitlementsAsync(request, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
                if (!response.Success)
                {
                    throw new InvalidOperationException("AI_SYNC_REJECTED");
                }
                // Older gRPC servers ignore unknown fields; require acknowledgement before trusting a policy sync.
                if ((snapshot.AiModels is not null && !response.ModelPolicyApplied) || (snapshot.AiUsageLimits is not null && !response.UsageLimitsApplied)) { await RestAsync(correlation); }
            }
            catch (RpcException error) when (error.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                await RestAsync(correlation);
            }
            await KnowledgeAsync();

        }
        catch (RpcException ex)
        {
            throw new InvalidOperationException("AI_SYNC_REJECTED", ex);
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException or SecurityTokenException or IOException)
        {
            throw new InvalidOperationException("AI_SYNC_NOT_CONFIGURED", e);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("AI_SYNC_TIMEOUT");
        }
    }
}
