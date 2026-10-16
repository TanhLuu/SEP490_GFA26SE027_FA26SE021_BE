using System.Net;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.API.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;
// Isolated HTTP authentication only: this host never registers a DbContext or an application worker.
public sealed class ActivityAuthenticationTests
{
    [Theory]
    [InlineData("billing", "valid", 200)]
    [InlineData("iam", "valid", 200)]
    [InlineData("billing", "resource", 401)]
    [InlineData("iam", "scope", 401)]
    [InlineData("billing", "audience", 401)]
    [InlineData("iam", "session", 401)]
    [InlineData("billing", "unsigned", 401)]
    [InlineData("iam", "long-lived", 401)]
    public async Task Machine_access_is_bound_to_caller_scope_and_requested_resource(string caller, string variant, int expected)
    {
        using var rsa = RSA.Create(2048); var id = Guid.NewGuid(); var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var prefix = caller == "iam" ? "IamTenantActivityAuthentication" : "BillingActivityAuthentication";
        var service = caller == "iam" ? "iam-service" : "billing-payment-service";
        var scope = caller == "iam" ? "tenant.activity.read" : "payments.activity.read";
        using var host = await new HostBuilder().ConfigureWebHost(web => web.UseTestServer()
            .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> {
                [$"{prefix}:Issuer"] = "test-service", [$"{prefix}:KeyId"] = "test", [$"{prefix}:PublicKeyPem"] = rsa.ExportSubjectPublicKeyInfoPem()
            })).ConfigureServices(services => {
                services.AddRouting(); services.AddAuthorization();
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, BillingActivityAuthentication>(BillingActivityAuthentication.SchemeName, _ => {})
                    .AddScheme<AuthenticationSchemeOptions, IamTenantActivityAuthentication>(IamTenantActivityAuthentication.SchemeName, _ => {});
            }).Configure(app => {
                app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapGet("/activity/{id:guid}", () => "ok")
                    .RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute {
                        AuthenticationSchemes = caller == "iam" ? IamTenantActivityAuthentication.SchemeName : BillingActivityAuthentication.SchemeName
                    }));
            })).StartAsync();
        var claims = new Dictionary<string, object> { ["sub"] = service, ["service"] = service,
            ["scope"] = variant == "scope" ? "iam.accounts.manage" : scope, ["resource_id"] = (variant == "resource" ? Guid.NewGuid() : id).ToString("D"),
            ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + (variant == "long-lived" ? 600 : 120) };
        if (variant == "session") claims["sid"] = Guid.NewGuid().ToString("D");
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
            Issuer = "test-service", Audience = variant == "audience" ? "wrong-service" : "platform-tenant-service", TokenType = "JWT", Claims = claims,
            SigningCredentials = variant == "unsigned" ? null : new(new RsaSecurityKey(rsa) { KeyId = "test", CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
        });
        using var http = host.GetTestClient(); http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal((HttpStatusCode)expected, (await http.GetAsync($"/activity/{id:D}")).StatusCode);
    }
}
