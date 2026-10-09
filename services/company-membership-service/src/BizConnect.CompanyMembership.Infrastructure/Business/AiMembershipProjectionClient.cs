using System.Text.Json;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.Contracts.Ai.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class AiMembershipProjectionClient(HttpClient client, IConfiguration config, TimeProvider clock) : IAiMembershipProjectionClient, IDisposable
{
    private static BusinessException Missing() => new(503, "AI_SYNC_NOT_CONFIGURED");

    public async Task SendAsync(AiMembershipSnapshot snapshot, CancellationToken ct)
    {
        var authority = config["AiContext:AllowedAuthority"];
        var localHttp = config["AiContext:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["AiContext:BaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && localHttp && (uri.IsLoopback || uri.Host == "ai-service")))) throw Missing();

        var issuer = config["AiServiceAuthentication:Issuer"];
        var audience = config["AiServiceAuthentication:Audience"];
        var kid = config["AiServiceAuthentication:KeyId"];
        var pem = config["AiServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 || issuer.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(audience) || audience.Length > 500 || audience.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(kid) || kid.Length > 128 || kid.Any(char.IsControl) || string.IsNullOrWhiteSpace(pem)) throw Missing();

        try
        {
            using var rsa = RSA.Create();
            if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) &&
                !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal)) throw Missing();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw Missing();

            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer,
                Audience = audience,
                TokenType = "JWT",
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "company-membership-service",
                    ["service"] = "company-membership-service",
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
            using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(uri, "/internal/ai/company-memberships"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", correlation);
            request.Content = JsonContent.Create(snapshot, options: new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new BusinessException(503, "AI_SYNC_REJECTED");
            // Never log tokens, profile bodies or downstream exception text. No retry: operator can repeat the bounded sync.
            }
            var correlation = Guid.NewGuid().ToString("D");
            var grpcRoot = config["AiContext:GrpcBaseUrl"];
            if (string.IsNullOrWhiteSpace(grpcRoot)) { await RestAsync(correlation); return; }
            if (!Uri.TryCreate(grpcRoot, UriKind.Absolute, out var grpcUri)
                || !string.Equals(grpcUri.Authority, config["AiContext:AllowedGrpcAuthority"], StringComparison.OrdinalIgnoreCase)
                || grpcUri.AbsolutePath != "/" || grpcUri.UserInfo.Length != 0 || grpcUri.Query.Length != 0 || grpcUri.Fragment.Length != 0
                || (grpcUri.Scheme != "https" && !(grpcUri.Scheme == "http" && localHttp && (grpcUri.IsLoopback || grpcUri.Host == "ai-service"))))
                throw Missing();
            using var channel = GrpcChannel.ForAddress(grpcUri, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
            var aiClient = new AiInternalService.AiInternalServiceClient(channel);
            var headers = new Metadata
            {
                { "Authorization", $"Bearer {token}" },
                { "X-Correlation-Id", correlation }
            };

            var request = new SyncCompanyMembershipRequest
            {
                TenantId = snapshot.TenantId.ToString("D"),
                CompanyId = snapshot.CompanyId.ToString("D"),
                MembershipId = snapshot.MembershipId.ToString("D"),
                CompanyVersion = snapshot.CompanyVersion,
                MembershipVersion = snapshot.MembershipVersion,
                Eligible = snapshot.Eligible,
                DisplayName = snapshot.DisplayName ?? string.Empty,
                Description = snapshot.Description ?? string.Empty
            };
            foreach (var ind in snapshot.Industries)
            {
                request.Industries.Add(ind);
            }
            foreach (var cap in snapshot.Capabilities)
            {
                request.Capabilities.Add(cap);
            }
            foreach (var prod in snapshot.Products)
            {
                request.Products.Add(prod);
            }

            try
            {
            var response = await aiClient.SyncCompanyMembershipAsync(request, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
            if (!response.Success)
            {
                throw new BusinessException(503, "AI_SYNC_REJECTED");
            }
            }
            catch (RpcException error) when (error.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                await RestAsync(correlation);
            }

        }
        catch (RpcException)
        {
            throw new BusinessException(503, "AI_SYNC_REJECTED");
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException or SecurityTokenException)
        {
            throw Missing();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "AI_SYNC_TIMEOUT");
        }
    }

    public void Dispose() => client.Dispose();
}
