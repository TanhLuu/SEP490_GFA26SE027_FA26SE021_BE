using System.Security.Cryptography;
using BizConnect.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class IamUserTokenValidatorTests : IDisposable
{
    private const string Section = "UnitUserAuthentication";
    private const string Issuer = "unit-iam";
    private const string Audience = "unit-audience";
    private const string Kid = "unit-kid";

    private readonly RSA _key = RSA.Create(2048);
    private readonly Guid _account = Guid.NewGuid();

    public void Dispose() => _key.Dispose();

    private static IamUserTokenValidationOptions DefaultOptions() => new()
    {
        Section = Section,
        Unconfigured = () => new InvalidOperationException("unconfigured")
    };

    [Fact]
    public async Task ValidToken_ReturnsTheAccountId()
    {
        var account = await IamUserTokenValidator.ValidateAsync(Token(), Config(), DefaultOptions(), default);

        Assert.Equal(_account, account);
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = Token(claims => { claims["iat"] = now - 720; claims["nbf"] = now - 720; claims["exp"] = now - 120; });

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Theory]
    [InlineData("other-issuer", Audience, Kid)]
    [InlineData(Issuer, "other-audience", Kid)]
    [InlineData(Issuer, Audience, "other-kid")]
    public async Task WrongIssuerAudienceOrKeyId_IsRejected(string issuer, string audience, string kid)
    {
        var token = Token(issuer: issuer, audience: audience, kid: kid);

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task WrongAlgorithm_IsRejected()
    {
        var token = Token(alg: SecurityAlgorithms.RsaSha384);

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task TamperedSignature_IsRejected()
    {
        var token = Token();
        // Change the first signature character: it always carries six signature bits. The last character of a
        // 256-byte signature carries only two, so swapping it (e.g. 'A' for 'B') can leave the signature unchanged.
        var start = token.LastIndexOf('.') + 1;
        var tampered = token[..start] + (token[start] == 'A' ? 'B' : 'A') + token[(start + 1)..];

        Assert.Null(await IamUserTokenValidator.ValidateAsync(tampered, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task UnsignedToken_IsRejected()
    {
        var claims = Claims();
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer, Audience = Audience, TokenType = "JWT", Claims = claims
        });

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task TokenLargerThanTheSizeLimit_IsRejected()
    {
        var token = Token(claims => claims["pad"] = new string('a', 9000));

        Assert.True(token.Length > 8192);
        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Theory]
    [InlineData("sub")]
    [InlineData("sid")]
    [InlineData("sst")]
    [InlineData("jti")]
    public async Task MissingContractClaim_IsRejected(string claim)
    {
        var token = Token(claims => claims.Remove(claim));

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Theory]
    [InlineData("sub", "not-a-guid")]
    [InlineData("sid", "00000000-0000-0000-0000-000000000000")]
    [InlineData("sst", "")]
    [InlineData("jti", "42")]
    public async Task ContractClaimThatIsNotANonEmptyGuid_IsRejected(string claim, string value)
    {
        var token = Token(claims => claims[claim] = value);

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task IssuedAtMustEqualNotBefore()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = Token(claims => claims["nbf"] = now - 1);

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task ExpiryMustBeAfterIssuedAt()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = Token(claims => { claims["iat"] = now; claims["nbf"] = now; claims["exp"] = now; });

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task IssuedAtInTheFuture_IsRejected()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = Token(claims => { claims["iat"] = now + 60; claims["nbf"] = now + 60; claims["exp"] = now + 660; });

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
    }

    [Fact]
    public async Task LifetimeOverOneHour_IsRejectedByDefaultAndAllowedWhenNoMaximumIsSet()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = Token(claims => { claims["iat"] = now - 5; claims["nbf"] = now - 5; claims["exp"] = now - 5 + 3700; });

        Assert.Null(await IamUserTokenValidator.ValidateAsync(token, Config(), DefaultOptions(), default));
        var unlimited = new IamUserTokenValidationOptions { Section = Section, MaximumLifetime = null, Unconfigured = () => new InvalidOperationException("unconfigured") };
        Assert.Equal(_account, await IamUserTokenValidator.ValidateAsync(token, Config(), unlimited, default));
    }

    [Fact]
    public async Task MissingTrustConfiguration_ThrowsTheCallerException()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{Section}:Audience"] = Audience,
            [$"{Section}:KeyId"] = Kid,
            [$"{Section}:PublicKeyPem"] = _key.ExportSubjectPublicKeyInfoPem()
        }).Build();

        await Assert.ThrowsAsync<InvalidOperationException>(() => IamUserTokenValidator.ValidateAsync(Token(), configuration, DefaultOptions(), default));
    }

    [Fact]
    public async Task InvalidConfiguredPublicKey_ThrowsTheCallerException()
    {
        using var weak = RSA.Create(1024);
        var invalidKeys = new[]
        {
            _key.ExportPkcs8PrivateKeyPem(),
            _key.ExportRSAPrivateKeyPem(),
            weak.ExportSubjectPublicKeyInfoPem(),
            "not-a-key"
        };

        foreach (var pem in invalidKeys)
            await Assert.ThrowsAsync<InvalidOperationException>(() => IamUserTokenValidator.ValidateAsync(Token(), Config(pem), DefaultOptions(), default));
    }

    [Fact]
    public async Task ChangedPemInConfiguration_IsParsedAgainAndUsedForValidation()
    {
        using var replacement = RSA.Create(2048);
        var tokenOld = Token();
        var tokenNew = Token(key: replacement);

        Assert.Equal(_account, await IamUserTokenValidator.ValidateAsync(tokenOld, Config(), DefaultOptions(), default));
        Assert.Null(await IamUserTokenValidator.ValidateAsync(tokenOld, Config(replacement.ExportSubjectPublicKeyInfoPem()), DefaultOptions(), default));
        Assert.Equal(_account, await IamUserTokenValidator.ValidateAsync(tokenNew, Config(replacement.ExportSubjectPublicKeyInfoPem()), DefaultOptions(), default));
    }

    [Fact]
    public void ValidateClaims_ChecksTheContractOnAnAlreadyValidatedToken()
    {
        var valid = new JsonWebTokenHandler().ReadJsonWebToken(Token());
        Assert.Equal(_account, IamUserTokenValidator.ValidateClaims(valid, Kid, DefaultOptions()));
        Assert.Null(IamUserTokenValidator.ValidateClaims(valid, "other-kid", DefaultOptions()));

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var longLived = new JsonWebTokenHandler().ReadJsonWebToken(Token(claims => { claims["iat"] = now - 5; claims["nbf"] = now - 5; claims["exp"] = now - 5 + 3700; }));
        Assert.Null(IamUserTokenValidator.ValidateClaims(longLived, Kid, DefaultOptions()));
        Assert.Equal(_account, IamUserTokenValidator.ValidateClaims(longLived, Kid, new IamUserTokenValidationOptions { MaximumLifetime = null }));

        var missingSession = new JsonWebTokenHandler().ReadJsonWebToken(Token(claims => claims.Remove("sid")));
        Assert.Null(IamUserTokenValidator.ValidateClaims(missingSession, Kid, DefaultOptions()));
    }

    private Dictionary<string, object> Claims()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return new Dictionary<string, object>
        {
            ["sub"] = _account.ToString("D"),
            ["sid"] = Guid.NewGuid().ToString("D"),
            ["sst"] = Guid.NewGuid().ToString("D"),
            ["jti"] = Guid.NewGuid().ToString("D"),
            ["iat"] = now,
            ["nbf"] = now,
            ["exp"] = now + 600
        };
    }

    private string Token(Action<Dictionary<string, object>>? edit = null, RSA? key = null, string kid = Kid,
        string issuer = Issuer, string audience = Audience, string alg = SecurityAlgorithms.RsaSha256)
    {
        var claims = Claims();
        edit?.Invoke(claims);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = claims,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key ?? _key) { KeyId = kid }, alg)
        });
    }

    private IConfiguration Config(string? pem = null) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{Section}:Issuer"] = Issuer,
            [$"{Section}:Audience"] = Audience,
            [$"{Section}:KeyId"] = Kid,
            [$"{Section}:PublicKeyPem"] = pem ?? _key.ExportSubjectPublicKeyInfoPem()
        }).Build();
}
