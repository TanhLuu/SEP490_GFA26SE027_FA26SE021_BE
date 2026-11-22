using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.Infrastructure.External;
// Only the fixed owning-service audiences/routes are used by concrete ports below.
public sealed class CommunityPrivateClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config, IHostEnvironment environment, ICurrentActor actor, TimeProvider clock)
{
    internal Grpc.Net.Client.GrpcChannel Channel(Uri endpoint) => Grpc.Net.Client.GrpcChannel.ForAddress(endpoint, new Grpc.Net.Client.GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false });
    internal DateTime Deadline => DateTime.UtcNow.Add(http.Timeout);

    public (Uri Endpoint, string Token) GetGrpcContext(Guid tenant, string audience)
    {
        if (tenant == Guid.Empty || actor.AccountId is null || actor.TenantId != tenant)
            throw new ForbiddenException();
        var endpoint = audience switch
        {
            "platform-tenant-service" => CommunityHttp.Endpoint(config, environment, "PlatformCapabilities"),
            "company-membership-service" => CommunityHttp.Endpoint(config, environment, "CompanyMembership"),
            "iam-service" => new Uri(config["Jwt:IamBaseUrl"] ?? throw new ExternalDependencyUnavailableException()),
            _ => throw new ExternalDependencyUnavailableException()};
        var token = CreateMachineToken(tenant, audience);
        return (endpoint, token);
    }

    public string CreateMachineToken(Guid tenant, string audience, string scope = "community.lookup.read")
    {
        var issuer = config["CommunityLookupServiceAuthentication:Issuer"];
        var kid = config["CommunityLookupServiceAuthentication:KeyId"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid))
            throw new ExternalDependencyUnavailableException();
        using var rsa = RSA.Create();
        try
        {
            var pem = config["CommunityLookupServiceAuthentication:PrivateKeyPem"] ?? "";
            if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
                throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null)
                throw new CryptographicException();
        }
        catch (Exception e)when (e is ArgumentException or CryptographicException)
        {
            throw new ExternalDependencyUnavailableException();
        }

        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return new JsonWebTokenHandler
        {
            SetDefaultTimesOnTokenCreation = false
        }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "community-event-service", ["service"] = "community-event-service", ["scope"] = scope, ["tenant_id"] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120 }, SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
    }

    public async Task<JsonDocument> ReadAsync(Guid tenant, string audience, string path, object? body, CancellationToken ct, int maxBytes = 131072)
    {
        if (tenant == Guid.Empty || actor.AccountId is null || actor.TenantId != tenant)
            throw new ForbiddenException();
        return await ReadCoreAsync(tenant, audience, path, body, ct, maxBytes);
    }

    // Public content has no user identity. Only this fixed, tenant-bound service lookup may run anonymously.
    public Task<JsonDocument> ReadCommunityOperationalAsync(Guid tenant, CancellationToken ct)
    {
        if (tenant == Guid.Empty)
            throw new ForbiddenException();
        return ReadCoreAsync(tenant, "platform-tenant-service", $"api/internal/community/tenants/{tenant:D}/operational", null, ct, 16384);
    }

    public Task<JsonDocument> ReadCommunityTenantStatusAsync(Guid tenant, CancellationToken ct)
    {
        if (tenant == Guid.Empty) throw new ForbiddenException();
        return ReadCoreAsync(tenant, "platform-tenant-service", $"api/internal/community/tenants/{tenant:D}/status", null, ct, 16384);
    }

    private async Task<JsonDocument> ReadCoreAsync(Guid tenant, string audience, string path, object? body, CancellationToken ct, int maxBytes)
    {
        var endpoint = audience switch
        {
            "platform-tenant-service" => CommunityHttp.Endpoint(config, environment, "PlatformCapabilities"),
            "company-membership-service" => CommunityHttp.Endpoint(config, environment, "CompanyMembership"),
            "iam-service" => new Uri(config["Jwt:IamBaseUrl"] ?? throw new ExternalDependencyUnavailableException()),
            _ => throw new ExternalDependencyUnavailableException()};
        var token = CreateMachineToken(tenant, audience);
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Correlation-Id", CommunityHttp.Correlation(accessor));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        try
        {
            return await CommunityHttp.JsonAsync(http, request, ct, maxBytes: maxBytes) ?? throw new ExternalDependencyUnavailableException();
        }
        catch (Exception e)when (e is UnauthenticatedException or ForbiddenException or ConflictException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
