using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Auth;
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
        return GrpcContextCore(tenant, audience);
    }

    /// <summary>The voter-list lookup has no user identity when the lifecycle sweep takes the list at a session's start
    /// time (the session was opened ahead of it). Callers authorize first: opening requires voting management, and the
    /// sweep only acts on a session already stored under this association. Only this fixed, tenant-bound lookup of
    /// company-membership-service may run without a user.</summary>
    public (Uri Endpoint, string Token) GetVotingEligibilityContext(Guid tenant)
    {
        if (tenant == Guid.Empty)
            throw new ForbiddenException();
        return GrpcContextCore(tenant, "company-membership-service");
    }

    /// <summary>The same sweep first asks platform-tenant-service whether the association's package still includes voting,
    /// so a session whose package lost voting before its start never invites members who could not vote. The answer is
    /// one tenant-bound yes/no; user-facing callers authorize before asking it.</summary>
    public (Uri Endpoint, string Token) GetVotingCapabilityContext(Guid tenant)
    {
        if (tenant == Guid.Empty)
            throw new ForbiddenException();
        return GrpcContextCore(tenant, "platform-tenant-service");
    }

    private (Uri Endpoint, string Token) GrpcContextCore(Guid tenant, string audience)
    {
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
        RsaSecurityKey signing;
        try
        {
            var pem = config["CommunityLookupServiceAuthentication:PrivateKeyPem"] ?? "";
            signing = SigningKeys.FromPem(pem, kid);
        }
        catch (Exception e)when (e is ArgumentException or CryptographicException)
        {
            throw new ExternalDependencyUnavailableException();
        }

        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return new JsonWebTokenHandler
        {
            SetDefaultTimesOnTokenCreation = false
        }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "community-event-service", ["service"] = "community-event-service", ["scope"] = scope, ["tenant_id"] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120 }, SigningCredentials = SigningKeys.Credentials(signing) });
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

    public Task<JsonDocument> ReadCommunityTenantStatusAsync(Guid tenant, bool interruptions, CancellationToken ct)
    {
        if (tenant == Guid.Empty) throw new ForbiddenException();
        return ReadCoreAsync(tenant, "platform-tenant-service", $"api/internal/community/tenants/{tenant:D}/status{(interruptions ? "?interruptions=true" : "")}", null, ct, 16384);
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
        // The lifecycle sweep asks for the association's status without a request of its own.
        request.Headers.Add("X-Correlation-Id", accessor.HttpContext is null ? Guid.NewGuid().ToString("D") : CommunityHttp.Correlation(accessor));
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
