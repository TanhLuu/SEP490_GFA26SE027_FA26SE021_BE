using System.Security.Cryptography;
using System.Text;
using BizConnect.PlatformTenant.API.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Uses the real machine-token handler without a database or a test authentication bypass.
public sealed class FinanceTenantSearchAuthenticationTests
{
    [Theory]
    [InlineData("payments.finance.read", "Hòa Bình", "Hòa Bình", true, true)]
    [InlineData("payments.finance.read", "Hòa Bình", "other", true, false)]
    [InlineData("payments.activity.read", "Hòa Bình", "Hòa Bình", true, false)]
    [InlineData("payments.finance.read", "Hòa Bình", "Hòa Bình", false, false)]
    public async Task FinanceReadRequiresMachineTrustAndExactQueryBinding(string scope, string signedSearch, string search, bool trusted, bool allowed)
    {
        using var rsa = RSA.Create(2048);
        using var outsider = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BillingActivityAuthentication:Issuer"] = "fixture",
            ["BillingActivityAuthentication:KeyId"] = "fixture",
            ["BillingActivityAuthentication:PublicKeyPem"] = rsa.ExportSubjectPublicKeyInfoPem()
        }).Build();
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(config);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, BillingActivityAuthentication>(BillingActivityAuthentication.SchemeName, _ => { });
        await using var provider = services.BuildServiceProvider();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "fixture", Audience = "platform-tenant-service", TokenType = "JWT",
            Claims = new Dictionary<string, object>
            {
                ["sub"] = "billing-payment-service", ["service"] = "billing-payment-service", ["scope"] = scope,
                ["jti"] = Guid.NewGuid().ToString(), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120,
                ["query_hash"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signedSearch)))
            },
            SigningCredentials = new(new RsaSecurityKey(trusted ? rsa : outsider) { KeyId = "fixture" }, SecurityAlgorithms.RsaSha256)
        });
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Method = "GET";
        context.Request.Path = "/api/internal/billing/tenant-search";
        context.Request.QueryString = new QueryString("?search=" + Uri.EscapeDataString(search));
        context.Request.Headers.Authorization = "Bearer " + token;
        var result = await context.AuthenticateAsync(BillingActivityAuthentication.SchemeName);
        Assert.Equal(allowed, result.Succeeded);
    }
}
