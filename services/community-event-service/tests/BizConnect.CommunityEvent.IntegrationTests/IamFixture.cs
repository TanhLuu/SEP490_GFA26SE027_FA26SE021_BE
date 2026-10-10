using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.IntegrationTests;

// Controlled IAM HTTP authority, independent of token mutable claims. Production verifier/projector remains in use.
internal sealed class IamFixture
{
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, Claim[]> _authority = new();
    public bool Revoked { get; set; }
    public bool Unavailable { get; set; }
    public bool RemoveAdminPermission { get; set; }
    public int Calls { get; private set; }
    public void Configure(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:Issuer", "content-tests");
        builder.UseSetting("Jwt:Audience", "content-tests");
        builder.UseSetting("Jwt:KeyId", "test-iam");
        builder.UseSetting("Jwt:PublicKeyPem", _rsa.ExportSubjectPublicKeyInfoPem());
        builder.UseSetting("Jwt:IamBaseUrl", "https://iam.test/");
        builder.ConfigureServices(services => services.AddHttpClient<IamUserClient>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this)));
    }
    public string Token(IEnumerable<Claim> authority, string issuer = "content-tests", string audience = "content-tests",
        bool wrongKey = false, bool expired = false, bool hmac = false, IEnumerable<Claim>? injected = null)
    {
        var claims = authority.ToArray();
        var account = claims.Single(x => x.Type == "sub").Value;
        var now = DateTimeOffset.UtcNow.AddMinutes(expired ? -20 : -1);
        var payload = new List<Claim>
        {
            new("sub", account), new("sid", Guid.NewGuid().ToString()), new("sst", Guid.NewGuid().ToString()),
            new("jti", Guid.NewGuid().ToString()), new("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        if (injected is not null) payload.AddRange(injected);
        var key = new RsaSecurityKey((wrongKey ? RSA.Create(2048) : _rsa).ExportParameters(true)) { KeyId = "test-iam" };
        SigningCredentials credentials = hmac ? new(new SymmetricSecurityKey(new byte[32]), SecurityAlgorithms.HmacSha256) : new(key, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience, payload, now.UtcDateTime, now.AddMinutes(10).UtcDateTime, credentials));
        _authority[token] = claims;
        return token;
    }
    private sealed class Handler(IamFixture fixture) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            fixture.Calls++;
            // This fixture implements the REST authority. Signal the supported gRPC fallback,
            // rather than returning JSON to a gRPC request introduced by the current client.
            if (request.Content?.Headers.ContentType?.MediaType == "application/grpc")
            {
                var unavailable = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = new ByteArrayContent([]) };
                unavailable.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
                unavailable.Headers.Add("grpc-status", "12");
                return Task.FromResult(unavailable);
            }
            if (fixture.Unavailable) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            if (fixture.Revoked || !fixture._authority.TryGetValue(request.Headers.Authorization?.Parameter ?? "", out var claims))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            string? Get(string type) => claims.SingleOrDefault(x => x.Type == type)?.Value;
            var account = Guid.Parse(Get("sub")!); var role = Get("role"); var path = request.RequestUri!;
            HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
            if (path.AbsolutePath == "/api/accounts/me")
                return Task.FromResult(Json(new { accountId = account, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow }));
            var company = Get("company_id");
            var companyCall = path.AbsolutePath.EndsWith("/company-access", StringComparison.Ordinal);
            if (companyCall && (role != "BUSINESS_OWNER" || company is null))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            var scope = companyCall ? "COMPANY" : path.Query.Contains("scopeType=TENANT", StringComparison.Ordinal) ? "TENANT" : "PLATFORM";
            var requestedId = companyCall ? company : path.Query.Split("scopeId=").LastOrDefault();
            var tenant = Get("tenant_id");
            var scopeId = scope == "PLATFORM" ? (Guid?)null : Guid.Parse(requestedId!);
            var valid = scope switch
            {
                "COMPANY" => role == "BUSINESS_OWNER",
                "TENANT" => requestedId == tenant && (role == "ASSOCIATION_ADMIN" || role == "CUSTOM" && Get("scope_type") == "TENANT"),
                _ => role == "SUPER_ADMIN"
            };
            var permissions = claims.Where(x => x.Type == "permission").Select(x => x.Value).ToList();
            if (role == "ASSOCIATION_ADMIN") permissions.AddRange(CommunityPermissions.AdminBaseline);
            if (fixture.RemoveAdminPermission) permissions.RemoveAll(x => x == CommunityPermissions.CONTENT_MANAGE);
            return Task.FromResult(Json(new
            {
                scopeType = scope, scopeId,
                roles = valid ? new[] { new { code = role == "CUSTOM" ? "TENANT_EDITOR" : role, type = role == "CUSTOM" ? "CUSTOM" : "SYSTEM" } } : [],
                permissions = valid ? permissions.Distinct().ToArray() : [], mfaVerified = true
            }));
        }
    }
}
