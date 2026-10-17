using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class AssociationAdminLookupTests
{
    private static IamCompanyOwnerLookup Client(HttpMessageHandler handler)
    {
        using var rsa = RSA.Create(2048);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IamOwnerProvisioning:BaseUrl"] = "https://iam.test/",
            ["IamOwnerProvisioning:AllowedAuthority"] = "iam.test",
            ["IamCompanyServiceAuthentication:Issuer"] = "https://company.test",
            ["IamCompanyServiceAuthentication:KeyId"] = "test-key",
            ["IamCompanyServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        return new(new HttpClient(handler), new(configuration, TimeProvider.System), configuration);
    }
    [Fact]
    public async Task LookupUsesSignedTenantScopeAndDeduplicatesRecipients()
    {
        var tenant = Guid.NewGuid(); var account = Guid.NewGuid();
        using var client = Client(new Handler(async (request, ct) =>
        {
            Assert.Equal("https://iam.test/api/internal/company/association-admins", request.RequestUri!.AbsoluteUri);
            var input = await request.Content!.ReadFromJsonAsync<Dictionary<string, Guid>>(ct);
            Assert.Equal(tenant, input!["tenantId"]);
            var jwt = new JsonWebTokenHandler().ReadJsonWebToken(request.Headers.Authorization!.Parameter);
            Assert.Equal(tenant.ToString("D"), jwt.GetClaim("tenant_id").Value);
            Assert.Equal("iam.company-owner.lookup", jwt.GetClaim("scope").Value);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { accountIds = new[] { account, account } }) };
        }));
        Assert.Equal(account, Assert.Single(await client.AssociationAdminsAsync(tenant, default)));
    }
    [Theory]
    [InlineData("{\"accountIds\":[]}")] [InlineData("{\"accountIds\":[\"00000000-0000-0000-0000-000000000000\"]}")]
    [InlineData("{}")] [InlineData("not json")]
    public async Task InvalidRecipientsAreNotSilentlyAcknowledged(string body)
    {
        using var client = Client(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") })));
        var error = await Assert.ThrowsAsync<BusinessException>(() => client.AssociationAdminsAsync(Guid.NewGuid(), default));
        Assert.Equal(503, error.Status);
    }
    [Fact]
    public async Task UnavailableIamLeavesTheNotificationRetryable()
    {
        using var client = Client(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        Assert.Equal("ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => client.AssociationAdminsAsync(Guid.NewGuid(), default))).Code);
    }
    [Fact]
    public async Task RepresentativeLookupUsesCompanySignedScopeAndOnlyReturnsTheCurrentName()
    {
        var company = Guid.NewGuid();
        using var client = Client(new Handler((request, _) =>
        {
            Assert.Equal($"https://iam.test/api/internal/company/{company:D}/representative", request.RequestUri!.AbsoluteUri);
            var jwt = new JsonWebTokenHandler().ReadJsonWebToken(request.Headers.Authorization!.Parameter);
            Assert.Equal(company.ToString("D"), jwt.GetClaim("company_id").Value);
            Assert.Equal("iam.company-owner.manage", jwt.GetClaim("scope").Value);
            Assert.False(jwt.TryGetClaim("tenant_id", out var unexpectedTenant));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { displayName = "Current name" }) });
        }));
        Assert.Equal("Current name", await client.NameAsync(company, default));
    }
    [Fact]
    public async Task RepresentativeLookupDoesNotAcceptMalformedControlCharacterNames()
    {
        using var client = Client(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { displayName = "Invalid\nname" }) })));
        Assert.Equal("IAM_OWNER_LOOKUP_INVALID", (await Assert.ThrowsAsync<BusinessException>(() => client.NameAsync(Guid.NewGuid(), default))).Code);
    }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct); }
}
