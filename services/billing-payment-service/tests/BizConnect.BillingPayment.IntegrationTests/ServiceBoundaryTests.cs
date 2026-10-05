using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.BillingPayment.Testing;
using BizConnect.BillingPayment.Infrastructure.Seeding;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class ServiceBoundaryTests(PostgreSqlFixture fixture)
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InternalApis_ValidateRealServiceTokensNarrowPermissionsAndTenantScopeWhileDefaultRuntimeFailsClosed()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using (var db = database.OpenContext()) await new DevelopmentDataSeeder(db).SeedAsync(true, true, default);
        using var keys = new ServiceTokens(); using var transport = new MoMoFixture(); await using var api = new PaymentApi(database, transport, keys);
        var request = new { membershipFeeObligationId = Guid.NewGuid(), tenantId = BillingApi.TenantA,
            companyId = Guid.NewGuid(), membershipTierId = DevelopmentDataSeeder.TierId, dueAt = DateTimeOffset.UtcNow.AddDays(1) };
        const string path = "/api/internal/billing/membership-fee-invoices";
        using var allowed = api.Client(keys.Token());
        Assert.Equal(HttpStatusCode.Created, (await allowed.PostAsJsonAsync(path, request)).StatusCode);
        var recovery = path + "/by-source/" + request.membershipFeeObligationId + "?tenantId=" + request.tenantId;
        Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync(recovery)).StatusCode);
        using var anonymous = api.Client(null);
        anonymous.DefaultRequestHeaders.Add("X-Service-Name", "company-membership-service");
        anonymous.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
        anonymous.DefaultRequestHeaders.Add("X-Tenant-Id", BillingApi.TenantA.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(path, request)).StatusCode);
        using var wrong = RSA.Create(2048);
        var unsigned = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}") + "." + Base64UrlEncoder.Encode("{}") + ".";
        foreach (var token in new[] { keys.Token(issuer: "wrong"), keys.Token(audience: "wrong"), keys.Token(keyId: "unknown"), keys.Token(age: 300), keys.Token(age: -500),
            keys.Token(signer: wrong), keys.Token(algorithm: SecurityAlgorithms.RsaSha512), keys.Token(lifetime: 900), unsigned, "fake-token" })
        {
            using var invalid = api.Client(token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await invalid.PostAsJsonAsync(path, request)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await invalid.GetAsync(recovery)).StatusCode);
        }
        foreach (var token in new[] { keys.Token(service: "other-service"), keys.Token(scope: ""), keys.Token(scope: "billing.all"),
            keys.Token(tenant: BillingApi.TenantB), keys.Token(scope: "billing.membership-fee.read") })
        { using var denied = api.Client(token); Assert.Equal(HttpStatusCode.Forbidden, (await denied.PostAsJsonAsync(path, request)).StatusCode); }
        using var writeOnly = api.Client(keys.Token(scope: "billing.membership-fee.create"));
        Assert.Equal(HttpStatusCode.Forbidden, (await writeOnly.GetAsync(recovery)).StatusCode);
        using var foreign = api.Client(keys.Token(tenant: BillingApi.TenantB));
        Assert.Equal(HttpStatusCode.Forbidden, (await foreign.GetAsync(recovery)).StatusCode);
        await using var closed = new PaymentApi(database, transport); using var noKey = closed.Client(keys.Token());
        var response = await noKey.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
        Assert.Equal("TRUSTED_SERVICE_AUTHENTICATION_NOT_CONFIGURED", body.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, (await noKey.GetAsync("/health")).StatusCode);
    }
}
