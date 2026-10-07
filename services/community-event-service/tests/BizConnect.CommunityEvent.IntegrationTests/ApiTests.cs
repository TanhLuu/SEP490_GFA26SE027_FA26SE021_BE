using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class ApiTests
{
    private const string Key = "test-only-signing-key-at-least-32-bytes-long";
    private static WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=community_event_db;Username=test;Password=test;Timeout=1");
        builder.UseSetting("Jwt:Issuer", "test-issuer");
        builder.UseSetting("Jwt:Audience", "test-audience");
        builder.UseSetting("Jwt:SigningKey", Key);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddControllers().AddApplicationPart(typeof(AuthorizationFixtureController).Assembly);
        });
    });

    private static string Token(Guid tenant, string issuer = "test-issuer", string audience = "test-audience",
        string key = Key, bool expired = false)
    {
        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience,
            [new("sub", Guid.NewGuid().ToString()), new("role", "ASSOCIATION_ADMIN"), new("tenant_id", tenant.ToString())],
            now.AddHours(-2), expired ? now.AddHours(-1) : now.AddMinutes(5),
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)));
    }

    [Fact]
    public async Task ProtectedEndpointRequiresAuthentication()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/system/info")).StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.Forbidden)]
    public async Task TenantBoundaryUsesValidatedIdentity(bool ownTenant, HttpStatusCode expected)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var tenant = Guid.NewGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(tenant));
        var response = await client.GetAsync($"/test/authorization/{(ownTenant ? tenant : Guid.NewGuid())}");
        Assert.Equal(expected, response.StatusCode);
        if (!ownTenant) Assert.Contains("traceId", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("signature")]
    [InlineData("expired")]
    public async Task InvalidJwtIsRejected(string kind)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(Guid.NewGuid(),
            kind == "issuer" ? "wrong" : "test-issuer", kind == "audience" ? "wrong" : "test-audience",
            kind == "signature" ? Key + "wrong" : Key, kind == "expired"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/system/info")).StatusCode);
    }

    [Fact]
    public async Task SwaggerLoadsWithBearerDefinition()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bearer", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("validation", 400)]
    [InlineData("unauthenticated", 401)]
    [InlineData("forbidden", 403)]
    [InlineData("missing", 404)]
    [InlineData("conflict", 409)]
    [InlineData("concurrency", 409)]
    [InlineData("external", 503)]
    [InlineData("unexpected", 500)]
    public async Task ErrorsAreMappedWithoutSensitiveDetails(string kind, int status)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/test/errors/" + kind);
        Assert.Equal(status, (int)response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret-marker", body);
        Assert.Contains("traceId", body);
    }

    [Fact]
    public async Task DatabaseOutageDoesNotBreakLiveness()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
    }
}

// This controller exists only in the test assembly, never in the production API.
[ApiController]
public sealed class AuthorizationFixtureController(ICommunityAccessAuthorizer authorizer) : ControllerBase
{
    [HttpGet("/test/authorization/{tenantId:guid}")]
    public IActionResult Check(Guid tenantId)
    {
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
        return Ok();
    }

    [AllowAnonymous]
    [HttpGet("/test/errors/{kind}")]
    public IActionResult Error(string kind) => throw (kind switch
    {
        "validation" => new ArgumentException("secret-marker"),
        "unauthenticated" => new UnauthenticatedException(),
        "forbidden" => new ForbiddenException(),
        "missing" => new NotFoundException(),
        "conflict" => new ConflictException(),
        "concurrency" => new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException("secret-marker"),
        "external" => new ExternalDependencyUnavailableException(),
        _ => new Exception("secret-marker")
    });
}
