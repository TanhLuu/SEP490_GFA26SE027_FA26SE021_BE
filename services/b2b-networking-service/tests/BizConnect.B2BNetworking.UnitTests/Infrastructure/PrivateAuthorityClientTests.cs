using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Infrastructure;

public sealed class PrivateAuthorityClientTests : IDisposable
{
    private readonly RSA _key = RSA.Create(2048);

    public void Dispose() => _key.Dispose();

    [Fact]
    public async Task GetGrpcContext_SignsTheScopeAndBindingClaimsWithTheConfiguredKey()
    {
        var company = Guid.NewGuid();

        var (endpoint, token) = Client(_key.ExportPkcs8PrivateKeyPem()).GetGrpcContext("iam-service", "company_id", company);

        Assert.Equal(new Uri("https://iam.test/"), endpoint);
        var jwt = await Validate(token);
        Assert.Equal("iam-service", jwt.Audiences.Single());
        Assert.Equal("unit-b2b", jwt.Issuer);
        Assert.Equal("unit-kid", jwt.Kid);
        Assert.Equal("RS256", jwt.Alg);
        Assert.Equal("b2b-networking-service", jwt.GetPayloadValue<string>("sub"));
        Assert.Equal("b2b-networking-service", jwt.GetPayloadValue<string>("service"));
        Assert.Equal("b2b.lookup.read", jwt.GetPayloadValue<string>("scope"));
        Assert.Equal(company.ToString("D"), jwt.GetPayloadValue<string>("company_id"));
        Assert.Equal(120, jwt.GetPayloadValue<long>("exp") - jwt.GetPayloadValue<long>("iat"));
        Assert.False(string.IsNullOrWhiteSpace(jwt.Id));
    }

    [Fact]
    public async Task GetGrpcContext_OmitsTheBindingWhenNoScopeIdIsGiven()
    {
        var (_, token) = Client(_key.ExportPkcs8PrivateKeyPem()).GetGrpcContext("company-membership-service");

        var jwt = await Validate(token);
        Assert.Equal("company-membership-service", jwt.Audiences.Single());
        Assert.False(jwt.TryGetPayloadValue<string>("company_id", out _));
        Assert.False(jwt.TryGetPayloadValue<string>("tenant_id", out _));
    }

    [Fact]
    public void GetGrpcContext_RejectsAPublicKeyAsSigningMaterial()
    {
        var error = Assert.Throws<RequestFailure>(() => Client(_key.ExportSubjectPublicKeyInfoPem()).GetGrpcContext("iam-service", "company_id", Guid.NewGuid()));

        Assert.Equal(503, error.Status);
        Assert.Equal("B2B_AUTHORITY_UNAVAILABLE", error.Code);
    }

    [Fact]
    public void GetGrpcContext_RejectsAWeakSigningKey()
    {
        using var weak = RSA.Create(1024);

        var error = Assert.Throws<RequestFailure>(() => Client(weak.ExportPkcs8PrivateKeyPem()).GetGrpcContext("iam-service", "company_id", Guid.NewGuid()));

        Assert.Equal(503, error.Status);
        Assert.Equal("B2B_AUTHORITY_UNAVAILABLE", error.Code);
    }

    private static PrivateAuthorityClient Client(string pem) =>
        new(new HttpClient(), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["B2BAuthorities:iam-service:BaseUrl"] = "https://iam.test/",
            ["B2BAuthorities:iam-service:AllowedAuthority"] = "iam.test",
            ["B2BAuthorities:company-membership-service:BaseUrl"] = "https://company.test/",
            ["B2BAuthorities:company-membership-service:AllowedAuthority"] = "company.test",
            ["B2BServiceAuthentication:Issuer"] = "unit-b2b",
            ["B2BServiceAuthentication:KeyId"] = "unit-kid",
            ["B2BServiceAuthentication:PrivateKeyPem"] = pem
        }).Build());

    private async Task<JsonWebToken> Validate(string token)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "unit-b2b", ValidateAudience = false, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKey = new RsaSecurityKey(_key.ExportParameters(false)) { KeyId = "unit-kid" }
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        return new JsonWebTokenHandler().ReadJsonWebToken(token);
    }
}
