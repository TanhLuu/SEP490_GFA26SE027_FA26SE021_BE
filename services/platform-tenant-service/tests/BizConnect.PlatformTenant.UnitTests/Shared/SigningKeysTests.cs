using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using BizConnect.Auth;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class SigningKeysTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "signing-keys-" + Guid.NewGuid().ToString("N"));

    public SigningKeysTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task LoadAsync_ReusesTheCachedKeyWhileTheFileIsUnchanged()
    {
        using var rsa = RSA.Create(2048);
        var path = WriteKey("private.pem", rsa.ExportPkcs8PrivateKeyPem());
        var clock = new StepClock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var first = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);
        clock.Advance(TimeSpan.FromSeconds(30));
        var second = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);

        Assert.Same(first, second);
        Assert.Equal("kid-1", first.KeyId);
        Assert.Equal(Convert.ToHexString(rsa.ExportParameters(false).Modulus!), Convert.ToHexString(first.Rsa.ExportParameters(false).Modulus!));
    }

    [Fact]
    public async Task LoadAsync_KeepsTheCachedKeyWhenTheFileIsCheckedAgainAndUnchanged()
    {
        using var rsa = RSA.Create(2048);
        var path = WriteKey("private.pem", rsa.ExportPkcs8PrivateKeyPem());
        var clock = new StepClock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var first = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);
        clock.Advance(TimeSpan.FromSeconds(120));
        var second = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);

        Assert.Same(first, second);
    }

    [Fact]
    public async Task LoadAsync_ReloadsAChangedFileOnlyOnceTheRecheckIntervalHasPassed()
    {
        using var original = RSA.Create(2048);
        using var replacement = RSA.Create(2048);
        var path = WriteKey("private.pem", original.ExportPkcs8PrivateKeyPem());
        var clock = new StepClock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var first = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);
        File.WriteAllText(path, replacement.ExportPkcs8PrivateKeyPem());
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(5));

        clock.Advance(TimeSpan.FromSeconds(59));
        var withinInterval = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);
        Assert.Same(first, withinInterval);

        clock.Advance(TimeSpan.FromSeconds(1));
        var rotated = await SigningKeys.LoadAsync(path, "kid-1", clock, TimeSpan.FromSeconds(60), default);
        Assert.NotSame(first, rotated);
        Assert.Equal(Convert.ToHexString(replacement.ExportParameters(false).Modulus!), Convert.ToHexString(rotated.Rsa.ExportParameters(false).Modulus!));
        // The replaced key is never disposed; a token still being signed with it must keep working.
        Assert.NotNull(first.Rsa.ExportParameters(false).Modulus);
    }

    [Fact]
    public async Task LoadAsync_ThrowsFileNotFoundWhenTheFileDoesNotExist() =>
        await Assert.ThrowsAsync<FileNotFoundException>(() => SigningKeys.LoadAsync(Path.Combine(_folder, "missing.pem"), "kid", new StepClock(DateTimeOffset.UnixEpoch), TimeSpan.FromSeconds(60), default));

    [Fact]
    public async Task LoadAsync_RejectsAPublicKey()
    {
        using var rsa = RSA.Create(2048);
        var path = WriteKey("public.pem", rsa.ExportSubjectPublicKeyInfoPem());

        await Assert.ThrowsAsync<CryptographicException>(() => SigningKeys.LoadAsync(path, "kid", new StepClock(DateTimeOffset.UnixEpoch), TimeSpan.FromSeconds(60), default));
        Assert.Throws<CryptographicException>(() => SigningKeys.FromPem(rsa.ExportSubjectPublicKeyInfoPem(), "kid"));
    }

    [Fact]
    public async Task LoadAsync_RejectsAWeakKey()
    {
        using var rsa = RSA.Create(1024);
        var pem = rsa.ExportPkcs8PrivateKeyPem();
        var path = WriteKey("weak.pem", pem);

        await Assert.ThrowsAsync<CryptographicException>(() => SigningKeys.LoadAsync(path, "kid", new StepClock(DateTimeOffset.UnixEpoch), TimeSpan.FromSeconds(60), default));
        Assert.Throws<CryptographicException>(() => SigningKeys.FromPem(pem, "kid"));
    }

    [Fact]
    public void FromPem_AcceptsPkcs8AndPkcs1PrivateKeys()
    {
        using var pkcs8 = RSA.Create(2048);
        using var pkcs1 = RSA.Create(2048);

        var fromPkcs8 = SigningKeys.FromPem(pkcs8.ExportPkcs8PrivateKeyPem(), "kid-pkcs8");
        var fromPkcs1 = SigningKeys.FromPem(pkcs1.ExportRSAPrivateKeyPem(), "kid-pkcs1");

        Assert.Equal("kid-pkcs8", fromPkcs8.KeyId);
        Assert.Equal("kid-pkcs1", fromPkcs1.KeyId);
        Assert.Equal(2048, fromPkcs8.Rsa.KeySize);
        Assert.Equal(2048, fromPkcs1.Rsa.KeySize);
    }

    [Fact]
    public void FromPem_CachesByPemAndKeyId()
    {
        using var rsa = RSA.Create(2048);
        using var other = RSA.Create(2048);
        var pem = rsa.ExportPkcs8PrivateKeyPem();

        var first = SigningKeys.FromPem(pem, "kid-a");
        var same = SigningKeys.FromPem(pem, "kid-a");
        var otherKeyId = SigningKeys.FromPem(pem, "kid-b");
        var otherKey = SigningKeys.FromPem(other.ExportPkcs8PrivateKeyPem(), "kid-a");

        Assert.Same(first, same);
        Assert.NotSame(first, otherKeyId);
        Assert.Equal("kid-b", otherKeyId.KeyId);
        Assert.Same(first.Rsa, same.Rsa);
        Assert.NotSame(first, otherKey);
    }

    [Fact]
    public void FromPem_RejectsEmptyText() =>
        Assert.Throws<CryptographicException>(() => SigningKeys.FromPem("", "kid"));

    [Fact]
    public void Credentials_SignsRs256TokensWithTheKeyIdAndSharedKey()
    {
        using var rsa = RSA.Create(2048);
        var key = SigningKeys.FromPem(rsa.ExportPkcs8PrivateKeyPem(), "kid-sign");
        var credentials = SigningKeys.Credentials(key);
        var now = DateTime.UtcNow;

        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "unit-issuer", Audience = "unit-audience", TokenType = "JWT",
            Claims = new Dictionary<string, object> { ["sub"] = "unit-service" },
            IssuedAt = now, NotBefore = now, Expires = now.AddMinutes(2),
            SigningCredentials = credentials
        });

        Assert.Equal("kid-sign", credentials.Key.KeyId);
        Assert.Equal(SecurityAlgorithms.RsaSha256, credentials.Algorithm);
        Assert.Same(key.Rsa, ((RsaSecurityKey)credentials.Key).Rsa);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("kid-sign", jwt.Header.Kid);
        Assert.Equal("RS256", jwt.Header.Alg);
        new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
        {
            ValidIssuer = "unit-issuer", ValidAudience = "unit-audience", ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKey = new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = "kid-sign" }
        }, out _);
    }

    private string WriteKey(string name, string pem)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, pem);
        return path;
    }

    private sealed class StepClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
