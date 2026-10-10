using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Real JWT bearer middleware and live-authority adapter, with an in-memory IAM HTTP boundary; no DB.
public sealed class IamJwksAuthenticationTests
{
    [Fact]
    public async Task RS256_via_cached_JWKS_still_checks_live_IAM_on_every_request()
    {
        using var fixture = new Fixture();
        var token = fixture.Token();
        using var first = await fixture.Call(token);
        using var second = await fixture.Call(token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, fixture.MetadataCalls);
        Assert.Equal(2, fixture.ProfileCalls);
        Assert.Equal(token, fixture.ForwardedToken);
        fixture.Revoked = true;
        using var revoked = await fixture.Call(token);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Equal(3, fixture.ProfileCalls);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("kid")]
    [InlineData("audience")]
    [InlineData("issuer")]
    [InlineData("expired")]
    [InlineData("HS256")]
    public async Task Invalid_token_never_reaches_live_authority(string fault)
    {
        using var fixture = new Fixture();
        using var response = await fixture.Call(fixture.Token(fault));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, fixture.ProfileCalls);
    }

    [Fact]
    public async Task Caller_role_headers_and_claims_cannot_replace_live_IAM_authority()
    {
        using var fixture = new Fixture { HasSuperAdmin = false };
        using var response = await fixture.Call(fixture.Token());
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(1, fixture.ProfileCalls);
    }

    [Theory]
    [InlineData("wrong-kid")]
    [InlineData("weak")]
    [InlineData("private")]
    [InlineData("duplicate")]
    [InlineData("redirect")]
    [InlineData("unavailable")]
    public async Task Invalid_or_unavailable_JWKS_fails_closed(string fault)
    {
        using var fixture = new Fixture { MetadataFault = fault };
        using var response = await fixture.Call(fixture.Token());
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, fixture.ProfileCalls);
    }

    [Fact]
    public async Task Explicit_static_PEM_remains_supported_without_metadata_fetch()
    {
        using var fixture = new Fixture(useJwks: false);
        using var response = await fixture.Call(fixture.Token());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, fixture.MetadataCalls);
    }

    [Fact]
    public void HTTP_authority_and_missing_static_key_are_rejected()
    {
        foreach (var values in new[] {
            Configuration(true, "http://iam.test/"), Configuration(false, "https://iam.test/") })
            Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddPlatformTenantAuthentication(values));
    }

    private static IConfiguration Configuration(bool jwks, string url, string pem = "") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> {
            ["Jwt:Issuer"] = "https://iam.test", ["Jwt:Audience"] = "bizconnect.tests", ["Jwt:KeyId"] = "iam-test",
            ["Jwt:IamBaseUrl"] = url, ["Jwt:UseJwks"] = jwks.ToString(), ["Jwt:PublicKeyPem"] = pem
        }).Build();

    private sealed class Fixture : IDisposable
    {
        private readonly RSA _rsa = RSA.Create(2048);
        private readonly TestServer _server;
        private readonly HttpClient _client;
        private readonly Guid _account = Guid.NewGuid();
        public int MetadataCalls;
        public int ProfileCalls;
        public bool Revoked;
        public bool HasSuperAdmin = true;
        public string? ForwardedToken;
        public string? MetadataFault;

        public Fixture(bool useJwks = true)
        {
            var config = Configuration(useJwks, "https://iam.test/", useJwks ? "" : _rsa.ExportSubjectPublicKeyInfoPem());
            _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
            {
                services.AddRouting();
                services.AddPlatformTenantAuthentication(config);
                services.AddHttpClient(IamJwksRetriever.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddHttpClient<IamUserClient>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
            }).Configure(app =>
            {
                app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapGet("/protected", context => context.Response.WriteAsync("allowed"))
                    .RequireAuthorization(AuthorizationPolicies.SuperAdminOnly));
            }));
            _client = _server.CreateClient();
        }

        public string Token(string? fault = null)
        {
            using var other = RSA.Create(2048);
            var now = DateTime.UtcNow.AddSeconds(-1);
            if (fault == "expired") now = now.AddHours(-1);
            SecurityKey key = fault == "HS256" ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32))
                : new RsaSecurityKey(fault == "signature" ? other : _rsa);
            key.KeyId = fault == "kid" ? "attacker" : "iam-test";
            var token = new JwtSecurityToken(fault == "issuer" ? "attacker" : "https://iam.test",
                fault == "audience" ? "attacker" : "bizconnect.tests", new[] {
                    new Claim("sub", _account.ToString()), new Claim("sid", Guid.NewGuid().ToString()),
                    new Claim("sst", Guid.NewGuid().ToString()), new Claim("jti", Guid.NewGuid().ToString()),
                    new Claim("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
                    new Claim("platform:verified_role", "SUPER_ADMIN")
                }, now, now.AddMinutes(15), new SigningCredentials(key, fault == "HS256" ? "HS256" : "RS256"));
            token.Header["jku"] = "https://attacker.invalid/keys";
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public async Task<HttpResponseMessage> Call(string token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/protected");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Role", "SUPER_ADMIN");
            request.Headers.Add("X-Tenant", Guid.NewGuid().ToString());
            request.Headers.Add("X-Permission", "*");
            return await _client.SendAsync(request);
        }

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            Assert.Equal("https://iam.test", request.RequestUri!.GetLeftPart(UriPartial.Authority));
            if (request.RequestUri.AbsolutePath == "/.well-known/jwks.json")
            {
                MetadataCalls++;
                Assert.Null(request.Headers.Authorization);
                if (MetadataFault is "redirect" or "unavailable")
                    return new HttpResponseMessage(MetadataFault == "redirect" ? HttpStatusCode.Redirect : HttpStatusCode.ServiceUnavailable)
                        { Headers = { Location = new Uri("https://attacker.invalid/keys") } };
                using var weak = RSA.Create(1024);
                var p = (MetadataFault == "weak" ? weak : _rsa).ExportParameters(false);
                var key = new Dictionary<string, object> {
                    ["kid"] = MetadataFault == "wrong-kid" ? "other-key" : "iam-test", ["kty"] = "RSA", ["alg"] = "RS256",
                    ["use"] = "sig", ["n"] = Base64UrlEncoder.Encode(p.Modulus!), ["e"] = Base64UrlEncoder.Encode(p.Exponent!)
                };
                if (MetadataFault == "private") key["d"] = "unexpected-private-parameter";
                return Json(new { keys = MetadataFault == "duplicate" ? new[] { key, key } : new[] { key } });
            }
            ForwardedToken = request.Headers.Authorization?.Parameter;
            if (request.RequestUri.AbsolutePath == "/api/accounts/me")
            {
                ProfileCalls++;
                return Revoked ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : Json(new { accountId = _account, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow });
            }
            Assert.Equal("/api/accounts/me/permissions", request.RequestUri.AbsolutePath);
            return Json(new { scopeType = "PLATFORM", scopeId = (string?)null, mfaVerified = true,
                roles = HasSuperAdmin ? new[] { new { code = "SUPER_ADMIN", type = "SYSTEM" } } : [], permissions = new[] { "platform.manage" } });
        }
        private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
        public void Dispose() { _client.Dispose(); _server.Dispose(); _rsa.Dispose(); }
        private sealed class Handler(Fixture fixture) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(fixture.Respond(request));
        }
    }
}
