using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using BizConnect.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class ServiceTokenAuthenticationTests : IDisposable
{
    private const string Section = "TestServiceTrust";
    private const string Issuer = "https://issuer.test";
    private const string Audience = "receiver-service";
    private const string Subject = "caller-service";
    private const string Scope = "test.scope";
    private const string KeyId = "test-kid";

    private readonly RSA _signingKey = RSA.Create(2048);
    private readonly RSA _otherKey = RSA.Create(2048);

    public void Dispose()
    {
        _signingKey.Dispose();
        _otherKey.Dispose();
    }

    [Fact]
    public async Task ValidToken_AuthenticatesAndProjectsClaims()
    {
        var options = Options();
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "tenant_id", OutputClaim = "tenant_id", Kind = ServiceTokenBindingKind.Guid });
        var tenant = Guid.NewGuid();
        var result = await AuthenticateAsync(options, Config(), Token(extra: ("tenant_id", tenant.ToString())));

        Assert.True(result.Succeeded, result.Failure?.ToString());
        Assert.Equal(Subject, result.Principal!.FindFirst("sub")!.Value);
        Assert.Equal(Scope, result.Principal.FindFirst("scope")!.Value);
        Assert.Equal(tenant.ToString("D"), result.Principal.FindFirst("tenant_id")!.Value);
    }

    [Fact]
    public async Task MissingAuthorization_ReturnsNoResult()
    {
        var result = await AuthenticateAsync(Options(), Config(), authorization: null);
        Assert.True(result.None);
    }

    [Theory]
    [InlineData("Basic abc")]
    [InlineData("Bearer")]
    [InlineData("bearer token")]
    public async Task InvalidAuthorizationHeader_Fails(string header)
    {
        var result = await AuthenticateAsync(Options(), Config(), header);
        Assert.False(result.Succeeded);
        Assert.Equal("Invalid service authentication.", result.Failure!.Message);
    }

    [Fact]
    public async Task DuplicateAuthorizationHeader_Fails()
    {
        var result = await AuthenticateAsync(Options(), Config(), Token(), context => context.Request.Headers.Append("Authorization", "Bearer other"));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task OverlongAuthorizationHeader_Fails()
    {
        var result = await AuthenticateAsync(Options(), Config(), "Bearer " + new string('a', 8200));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task MissingTrustConfiguration_Fails()
    {
        var options = Options();
        options.TrustNotConfiguredMessage = "Custom trust missing.";
        var result = await AuthenticateAsync(options, new ConfigurationBuilder().Build(), Token());
        Assert.False(result.Succeeded);
        Assert.Equal("Custom trust missing.", result.Failure!.Message);
    }

    [Fact]
    public async Task TrustFailureException_IsThrownWhenConfigured()
    {
        var options = Options();
        options.TrustFailureException = () => new InvalidOperationException("TRUST_NOT_CONFIGURED");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => AuthenticateAsync(options, new ConfigurationBuilder().Build(), Token()));
        Assert.Equal("TRUST_NOT_CONFIGURED", error.Message);
    }

    [Fact]
    public async Task InvalidPublicKey_FailsTrust()
    {
        var config = Config(publicPem: "-----BEGIN PUBLIC KEY-----\nnot-a-key\n-----END PUBLIC KEY-----");
        var result = await AuthenticateAsync(Options(), config, Token());
        Assert.False(result.Succeeded);
        Assert.Equal("Invalid service trust.", result.Failure!.Message);
    }

    [Fact]
    public async Task TooSmallPublicKey_FailsTrust()
    {
        using var weak = RSA.Create(1024);
        var config = Config(publicPem: weak.ExportSubjectPublicKeyInfoPem());
        var result = await AuthenticateAsync(Options(), config, Token());
        Assert.False(result.Succeeded);
        Assert.Equal("Invalid service trust.", result.Failure!.Message);
    }

    public static TheoryData<string, Func<RSA, string>> InvalidTokens => new()
    {
        { "wrong issuer", key => Token(key, issuer: "https://other.test") },
        { "wrong audience", key => Token(key, audience: "other-service") },
        { "wrong kid", key => Token(key, kid: "other-kid") },
        { "wrong subject", key => Token(key, subject: "other-service") },
        { "service mismatch", key => Token(key, service: "other-service") },
        { "missing service", key => Token(key, service: null) },
        { "missing scope", key => Token(key, scope: null) },
        { "wrong scope", key => Token(key, scope: "other.scope") },
        { "multiple scopes", key => Token(key, scope: "test.scope other.scope") },
        { "missing jti", key => Token(key, omitJti: true) },
        { "non-guid jti", key => Token(key, jti: "not-a-guid") },
        { "missing iat", key => Token(key, omitIat: true) },
        { "iat not equal nbf", key => Token(key, iat: DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5, nbf: DateTimeOffset.UtcNow.ToUnixTimeSeconds()) },
        { "expired", key => Token(key, iat: DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 600, nbf: DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 600, expires: DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60) },
        { "lifetime over 300 seconds", key => Token(key, lifetimeSeconds: 301) },
        { "issued in the future", key => Token(key, iat: DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60, nbf: DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60) },
        { "sid present", key => Token(key, extra: ("sid", Guid.NewGuid().ToString())) },
        { "sst present", key => Token(key, extra: ("sst", Guid.NewGuid().ToString())) },
        { "wrong typ", key => Token(key, typ: "at+jwt") },
    };

    [Theory]
    [MemberData(nameof(InvalidTokens))]
    public async Task InvalidToken_Fails(string _, Func<RSA, string> build)
    {
        var result = await AuthenticateAsync(Options(), Config(), build(_signingKey));
        Assert.False(result.Succeeded);
        Assert.Equal("Invalid service authentication.", result.Failure!.Message);
    }

    [Fact]
    public async Task TokenSignedByAnotherKey_Fails()
    {
        var result = await AuthenticateAsync(Options(), Config(), Token(_otherKey));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task UnsignedToken_Fails()
    {
        var header = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = Base64UrlEncoder.Encode($"{{\"iss\":\"{Issuer}\",\"aud\":\"{Audience}\",\"sub\":\"{Subject}\",\"service\":\"{Subject}\",\"scope\":\"{Scope}\",\"jti\":\"{Guid.NewGuid():D}\",\"iat\":{now},\"nbf\":{now},\"exp\":{now + 120}}}");
        var result = await AuthenticateAsync(Options(), Config(), $"Bearer {header}.{payload}.");
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ScopeListMode_AcceptsSpaceSeparatedScopeList()
    {
        var options = Options();
        options.ScopeIsSpaceSeparatedList = true;
        var result = await AuthenticateAsync(options, Config(), Token(scope: "first.scope test.scope last.scope"));
        Assert.True(result.Succeeded);
        Assert.Equal(Scope, result.Principal!.FindFirst("scope")!.Value);
    }

    [Fact]
    public async Task EmitScopeClaimFalse_OmitsScopeClaim()
    {
        var options = Options();
        options.EmitScopeClaim = false;
        var result = await AuthenticateAsync(options, Config(), Token());
        Assert.True(result.Succeeded);
        Assert.Null(result.Principal!.FindFirst("scope"));
    }

    [Fact]
    public async Task GuidBinding_MissingOrInvalid_FailsWithBindingMessage()
    {
        var options = Options();
        options.BindingFailureMessage = "Invalid service scope.";
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "tenant_id", OutputClaim = "tenant_id", Kind = ServiceTokenBindingKind.Guid });

        var missing = await AuthenticateAsync(options, Config(), Token());
        var invalid = await AuthenticateAsync(options, Config(), Token(extra: ("tenant_id", "not-a-guid")));
        var empty = await AuthenticateAsync(options, Config(), Token(extra: ("tenant_id", Guid.Empty.ToString())));

        Assert.Equal("Invalid service scope.", missing.Failure!.Message);
        Assert.Equal("Invalid service scope.", invalid.Failure!.Message);
        Assert.Equal("Invalid service scope.", empty.Failure!.Message);
    }

    [Fact]
    public async Task GuidBinding_EmitsCanonicalForm()
    {
        var options = Options();
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "company_id", OutputClaim = "company_id", Kind = ServiceTokenBindingKind.Guid });
        var company = Guid.NewGuid();
        var result = await AuthenticateAsync(options, Config(), Token(extra: ("company_id", company.ToString("B"))));
        Assert.True(result.Succeeded);
        Assert.Equal(company.ToString("D"), result.Principal!.FindFirst("company_id")!.Value);
    }

    [Fact]
    public async Task TenantOrPlatformBinding_AcceptsPlatformAndGuid_RejectsOther()
    {
        var options = Options();
        options.BindingFailureMessage = "Invalid scope binding.";
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "tenant", OutputClaim = "insights.read.tenant", Kind = ServiceTokenBindingKind.TenantOrPlatform });
        var tenant = Guid.NewGuid();

        var platform = await AuthenticateAsync(options, Config(), Token(extra: ("tenant", "PLATFORM")));
        var scoped = await AuthenticateAsync(options, Config(), Token(extra: ("tenant", tenant.ToString())));
        var missing = await AuthenticateAsync(options, Config(), Token());
        var invalid = await AuthenticateAsync(options, Config(), Token(extra: ("tenant", "nope")));

        Assert.True(platform.Succeeded);
        Assert.Equal("PLATFORM", platform.Principal!.FindFirst("insights.read.tenant")!.Value);
        Assert.True(scoped.Succeeded);
        Assert.Equal(tenant.ToString(), scoped.Principal!.FindFirst("insights.read.tenant")!.Value);
        Assert.Equal("Invalid scope binding.", missing.Failure!.Message);
        Assert.Equal("Invalid scope binding.", invalid.Failure!.Message);
    }

    [Fact]
    public async Task RouteResourceIdBinding_MustMatchRouteId()
    {
        var options = Options();
        options.BindingFailureMessage = "Invalid resource binding.";
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "resource_id", Kind = ServiceTokenBindingKind.RouteResourceId });
        var resource = Guid.NewGuid();

        var matching = await AuthenticateAsync(options, Config(), Token(extra: ("resource_id", resource.ToString())), context => context.Request.RouteValues["id"] = resource.ToString());
        var mismatched = await AuthenticateAsync(options, Config(), Token(extra: ("resource_id", resource.ToString())), context => context.Request.RouteValues["id"] = Guid.NewGuid().ToString());
        var missing = await AuthenticateAsync(options, Config(), Token(extra: ("resource_id", resource.ToString())));

        Assert.True(matching.Succeeded);
        Assert.Equal("Invalid resource binding.", mismatched.Failure!.Message);
        Assert.Equal("Invalid resource binding.", missing.Failure!.Message);
    }

    [Fact]
    public async Task QuerySearchHashBinding_MustMatchSignedHashOfSingleSearchQuery()
    {
        var options = Options();
        options.BindingFailureMessage = "Invalid query binding.";
        options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "query_hash", Kind = ServiceTokenBindingKind.QuerySearchHash });
        const string search = "acme";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(search)));

        var matching = await AuthenticateAsync(options, Config(), Token(extra: ("query_hash", hash)), context =>
        {
            context.Request.Method = "GET";
            context.Request.QueryString = new QueryString("?search=" + search);
        });
        var tampered = await AuthenticateAsync(options, Config(), Token(extra: ("query_hash", hash)), context =>
        {
            context.Request.Method = "GET";
            context.Request.QueryString = new QueryString("?search=other");
        });
        var notGet = await AuthenticateAsync(options, Config(), Token(extra: ("query_hash", hash)), context =>
        {
            context.Request.Method = "POST";
            context.Request.QueryString = new QueryString("?search=" + search);
        });
        var duplicate = await AuthenticateAsync(options, Config(), Token(extra: ("query_hash", hash)), context =>
        {
            context.Request.Method = "GET";
            context.Request.QueryString = new QueryString("?search=" + search + "&search=acme");
        });

        Assert.True(matching.Succeeded);
        Assert.Equal("Invalid query binding.", tampered.Failure!.Message);
        Assert.Equal("Invalid query binding.", notGet.Failure!.Message);
        Assert.Equal("Invalid query binding.", duplicate.Failure!.Message);
    }

    [Fact]
    public async Task OptionalTenantBinding_RespectsRequireTenant()
    {
        ServiceTokenAuthenticationOptions Build(bool requireTenant)
        {
            var options = Options();
            options.RequireTenant = requireTenant;
            options.Bindings.Add(new ServiceTokenBinding { SourceClaim = "tenant_id", OutputClaim = "platform.tenant", Kind = ServiceTokenBindingKind.OptionalTenant, FailureMessage = "A signed tenant scope is required." });
            return options;
        }

        var tenant = Guid.NewGuid();
        var requiredMissing = await AuthenticateAsync(Build(true), Config(), Token());
        var optionalMissing = await AuthenticateAsync(Build(false), Config(), Token());
        var present = await AuthenticateAsync(Build(true), Config(), Token(extra: ("tenant_id", tenant.ToString())));
        var presentInvalid = await AuthenticateAsync(Build(false), Config(), Token(extra: ("tenant_id", "bad")));

        Assert.Equal("A signed tenant scope is required.", requiredMissing.Failure!.Message);
        Assert.True(optionalMissing.Succeeded);
        Assert.Null(optionalMissing.Principal!.FindFirst("platform.tenant"));
        Assert.True(present.Succeeded);
        Assert.Equal(tenant.ToString("D"), present.Principal!.FindFirst("platform.tenant")!.Value);
        Assert.Equal("A signed tenant scope is required.", presentInvalid.Failure!.Message);
    }

    [Fact]
    public async Task FixedClaims_AreAddedToIdentity()
    {
        var options = Options();
        options.Claims.Add(new("producer", "platform-tenant-service"));
        var result = await AuthenticateAsync(options, Config(), Token());
        Assert.True(result.Succeeded);
        Assert.Equal("platform-tenant-service", result.Principal!.FindFirst("producer")!.Value);
    }

    [Fact]
    public async Task ScopeSelector_AndBindingSelector_SelectPerRequest()
    {
        var options = Options();
        options.ScopeSelector = context => context.Request.Path == "/special" ? "special.scope" : Scope;
        options.BindingSelector = context => context.Request.Path == "/special"
            ? [new ServiceTokenBinding { SourceClaim = "tenant_id", OutputClaim = "tenant_id", Kind = ServiceTokenBindingKind.Guid }]
            : [];
        var tenant = Guid.NewGuid();

        var normal = await AuthenticateAsync(options, Config(), Token(), context => context.Request.Path = "/normal");
        var special = await AuthenticateAsync(options, Config(), Token(scope: "special.scope", extra: ("tenant_id", tenant.ToString())), context => context.Request.Path = "/special");
        var specialMissingBinding = await AuthenticateAsync(options, Config(), Token(scope: "special.scope"), context => context.Request.Path = "/special");

        Assert.True(normal.Succeeded);
        Assert.True(special.Succeeded);
        Assert.Equal("special.scope", special.Principal!.FindFirst("scope")!.Value);
        Assert.False(specialMissingBinding.Succeeded);
    }

    [Fact]
    public void KeyCache_ReusesParsedKey_AndPicksUpChangedPem()
    {
        var section = "cache-test-" + Guid.NewGuid().ToString("N");
        var first = ServiceTokenKeyCache.GetParameters(section, _signingKey.ExportSubjectPublicKeyInfoPem());
        var second = ServiceTokenKeyCache.GetParameters(section, _signingKey.ExportSubjectPublicKeyInfoPem());
        var changed = ServiceTokenKeyCache.GetParameters(section, _otherKey.ExportSubjectPublicKeyInfoPem());

        Assert.Same(first.Modulus, second.Modulus);
        Assert.NotSame(first.Modulus, changed.Modulus);
    }

    private static ServiceTokenAuthenticationOptions Options() => new()
    {
        Section = Section,
        Audience = Audience,
        Subject = Subject,
        Scope = Scope
    };

    private IConfiguration Config(string section = Section, string? issuer = Issuer, string? keyId = KeyId, string? publicPem = null)
    {
        var values = new Dictionary<string, string?>();
        if (issuer is not null) values[$"{section}:Issuer"] = issuer;
        if (keyId is not null) values[$"{section}:KeyId"] = keyId;
        values[$"{section}:PublicKeyPem"] = publicPem ?? _signingKey.ExportSubjectPublicKeyInfoPem();
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private string Token(string? issuer = null, string? audience = null, string? kid = null, string? subject = null, string? service = Subject,
        string? scope = Scope, string? jti = null, long? iat = null, long? nbf = null, long? expires = null, long? lifetimeSeconds = null,
        string? typ = "JWT", (string Name, string Value)? extra = null, bool omitIat = false, bool omitJti = false)
        => Token(_signingKey, issuer, audience, kid, subject, service, scope, jti, iat, nbf, expires, lifetimeSeconds, typ, extra, omitIat, omitJti);

    private static string Token(RSA key, string? issuer = null, string? audience = null, string? kid = null, string? subject = null, string? service = Subject,
        string? scope = Scope, string? jti = null, long? iat = null, long? nbf = null, long? expires = null, long? lifetimeSeconds = null,
        string? typ = "JWT", (string Name, string Value)? extra = null, bool omitIat = false, bool omitJti = false)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var issued = iat ?? now;
        var begins = nbf ?? issued;
        var expiresAt = expires ?? (lifetimeSeconds is { } lifetime ? issued + lifetime : issued + 120);
        var claims = new List<Claim> { new("sub", subject ?? Subject) };
        if (!omitJti) claims.Add(new("jti", jti ?? Guid.NewGuid().ToString("D")));
        if (service is not null) claims.Add(new("service", service));
        if (scope is not null) claims.Add(new("scope", scope));
        if (extra is { } single) claims.Add(new(single.Name, single.Value));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer ?? Issuer,
            Audience = audience ?? Audience,
            Subject = new ClaimsIdentity(claims),
            TokenType = typ,
            IssuedAt = omitIat ? null : DateTimeOffset.FromUnixTimeSeconds(issued).UtcDateTime,
            NotBefore = DateTimeOffset.FromUnixTimeSeconds(begins).UtcDateTime,
            Expires = DateTimeOffset.FromUnixTimeSeconds(expiresAt).UtcDateTime,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key) { KeyId = kid ?? KeyId, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private static async Task<AuthenticateResult> AuthenticateAsync(ServiceTokenAuthenticationOptions options, IConfiguration config,
        string? authorization, Action<DefaultHttpContext>? configure = null)
    {
        var handler = new ServiceTokenAuthentication(new StaticOptionsMonitor<ServiceTokenAuthenticationOptions>(options),
            NullLoggerFactory.Instance, UrlEncoder.Default, config);
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        if (authorization is not null)
            context.Request.Headers.Authorization = authorization.Contains(' ') ? authorization : "Bearer " + authorization;
        configure?.Invoke(context);
        IAuthenticationHandler authenticationHandler = handler;
        await authenticationHandler.InitializeAsync(new AuthenticationScheme("TestScheme", null, typeof(ServiceTokenAuthentication)), context);
        return await authenticationHandler.AuthenticateAsync();
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
