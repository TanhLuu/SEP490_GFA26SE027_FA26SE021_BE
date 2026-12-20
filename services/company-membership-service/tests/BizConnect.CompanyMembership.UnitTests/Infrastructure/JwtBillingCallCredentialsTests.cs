using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Infrastructure;

public sealed class JwtBillingCallCredentialsTests : IDisposable
{
    private readonly RSA _key = RSA.Create(2048);
    // Validation runs against the real clock, so the fake clock starts at the current second.
    private static readonly DateTimeOffset BaseTime = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    public void Dispose() => _key.Dispose();

    [Fact]
    public async Task GetAsync_SignsTheScopeAndTenantBindingWithTheConfiguredKey()
    {
        var clock = new FixedClock(BaseTime);
        var tenant = Guid.NewGuid();

        var issued = await Credentials(_key.ExportPkcs8PrivateKeyPem(), clock).GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, tenant, default);

        Assert.Equal("Bearer", issued.Scheme);
        var jwt = await Validate(issued.Value);
        Assert.Equal("billing-payment-service", jwt.Audiences.Single());
        Assert.Equal("unit-company", jwt.Issuer);
        Assert.Equal("unit-kid", jwt.Kid);
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal("company-membership-service", jwt.GetPayloadValue<string>("sub"));
        Assert.Equal("company-membership-service", jwt.GetPayloadValue<string>("service"));
        Assert.Equal("billing.membership-fee.create", jwt.GetPayloadValue<string>("scope"));
        Assert.Equal(tenant.ToString("D"), jwt.GetPayloadValue<string>("tenant_id"));
        Assert.Equal(120, jwt.GetPayloadValue<long>("exp") - jwt.GetPayloadValue<long>("iat"));
    }

    [Fact]
    public async Task GetAsync_ReusesTheCachedTokenUntilItExpires()
    {
        var clock = new FixedClock(BaseTime);
        var credentials = Credentials(_key.ExportPkcs8PrivateKeyPem(), clock);
        var tenant = Guid.NewGuid();

        var first = await credentials.GetAsync(BillingCredentialPurpose.ServiceInvoiceRead, tenant, default);
        clock.Now = clock.Now.AddSeconds(30);
        var cached = await credentials.GetAsync(BillingCredentialPurpose.ServiceInvoiceRead, tenant, default);
        clock.Now = clock.Now.AddSeconds(80);
        var refreshed = await credentials.GetAsync(BillingCredentialPurpose.ServiceInvoiceRead, tenant, default);

        Assert.Equal(first.Value, cached.Value);
        Assert.NotEqual(first.Value, refreshed.Value);
        var jwt = await Validate(refreshed.Value);
        Assert.Equal("billing.membership-fee.read", jwt.GetPayloadValue<string>("scope"));
    }

    [Fact]
    public async Task GetAsync_RejectsAPublicKeyAsSigningMaterial()
    {
        var credentials = Credentials(_key.ExportSubjectPublicKeyInfoPem(), new FixedClock(DateTimeOffset.UnixEpoch));

        var error = await Assert.ThrowsAsync<BusinessException>(() => credentials.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, Guid.NewGuid(), default));

        Assert.Equal(503, error.Status);
        Assert.Equal("BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED", error.Code);
    }

    [Fact]
    public async Task GetAsync_RejectsAWeakSigningKey()
    {
        using var weak = RSA.Create(1024);
        var credentials = Credentials(weak.ExportPkcs8PrivateKeyPem(), new FixedClock(DateTimeOffset.UnixEpoch));

        var error = await Assert.ThrowsAsync<BusinessException>(() => credentials.GetAsync(BillingCredentialPurpose.ServiceInvoiceCreate, Guid.NewGuid(), default));

        Assert.Equal(503, error.Status);
        Assert.Equal("BILLING_TRUSTED_AUTHENTICATION_NOT_CONFIGURED", error.Code);
    }

    private static JwtBillingCallCredentials Credentials(string pem, TimeProvider clock) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BillingServiceAuthentication:Issuer"] = "unit-company",
            ["BillingServiceAuthentication:KeyId"] = "unit-kid",
            ["BillingServiceAuthentication:PrivateKeyPem"] = pem
        }).Build(), clock);

    private async Task<JsonWebToken> Validate(string token)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "unit-company", ValidateAudience = false, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKey = new RsaSecurityKey(_key.ExportParameters(false)) { KeyId = "unit-kid" }
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        return new JsonWebTokenHandler().ReadJsonWebToken(token);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
