using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

// An in-process HTTP host enforcing the inspected Billing RS256 trust contract. No Billing DB or payment provider.
internal sealed class TrustedBillingHost : IDisposable
{
    internal const string Issuer = "controlled-company-service-issuer";
    internal const string Kid = "ephemeral-billing-trust";
    internal readonly RSA Key = RSA.Create(2048);
    private readonly TestServer server;
    internal int Rules = 1;
    internal HttpStatusCode? Failure;
    internal int VerifiedCalls;
    internal MembershipFeeInvoiceRequestV1? Original;
    private readonly Guid invoiceId = Guid.NewGuid();
    internal TrustedBillingHost() => server = new TestServer(new WebHostBuilder().Configure(app => app.Run(Handle)));
    internal IConfigurationRoot Configuration() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    { ["BillingServiceAuthentication:Issuer"] = Issuer, ["BillingServiceAuthentication:KeyId"] = Kid,
        ["BillingServiceAuthentication:PrivateKeyPem"] = Key.ExportPkcs8PrivateKeyPem() }).Build();
    internal HttpClient Http() { var http = server.CreateClient(); http.BaseAddress = new Uri("https://localhost:5600"); return http; }
    internal BillingMembershipFeeClient Client() => new(Http(), new JwtBillingCallCredentials(Configuration(), TimeProvider.System), "https://localhost:5600");
    private async Task Handle(HttpContext context)
    {
        // REST-only host: a gRPC call finds no endpoint (Unimplemented), so the production client uses its REST fallback.
        if (context.Request.ContentType?.StartsWith("application/grpc", StringComparison.Ordinal) == true) { context.Response.StatusCode = 404; return; }
        var bearer = context.Request.Headers.Authorization.ToString();
        if (!bearer.StartsWith("Bearer ", StringComparison.Ordinal)) { context.Response.StatusCode = 401; return; }
        var validation = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(bearer[7..], new TokenValidationParameters
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(Key) { KeyId = Kid, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } },
            ValidateIssuer = true, ValidIssuer = Issuer, ValidateAudience = true, ValidAudience = "billing-payment-service",
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15), ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 },
            ValidTypes = new[] { "JWT" }, TryAllIssuerSigningKeys = false, IncludeTokenOnFailedValidation = false, LogTokenId = false
        });
        if (!validation.IsValid || validation.SecurityToken is not JsonWebToken token || token.Kid != Kid ||
            !token.TryGetPayloadValue<long>("iat", out var iat) || !token.TryGetPayloadValue<long>("nbf", out var nbf) ||
            !token.TryGetPayloadValue<long>("exp", out var exp) || exp <= iat || exp - iat > 300 || nbf != iat ||
            iat > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15 || !Guid.TryParse(token.Id, out var jti) || jti == Guid.Empty ||
            !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject ||
            !token.TryGetPayloadValue<string>("scope", out var scope)) { context.Response.StatusCode = 401; return; }
        var path = context.Request.Path.Value!;
        var expected = context.Request.Method == "POST" ? "billing.membership-fee.create" : "billing.membership-fee.read";
        if (service != "company-membership-service" || !scope.Split(' ').Contains(expected)) { context.Response.StatusCode = 403; return; }
        var query = context.Request.Query;
        MembershipFeeInvoiceRequestV1? command = context.Request.Method == "POST" ? await context.Request.ReadFromJsonAsync<MembershipFeeInvoiceRequestV1>() : null;
        var tenant = command?.TenantId ?? Guid.Parse(query["tenantId"]!);
        if (token.TryGetPayloadValue<string>("tenant_id", out var scopedTenant) && scopedTenant != tenant.ToString("D")) { context.Response.StatusCode = 403; return; }
        VerifiedCalls++;
        if (Failure is { } failure) { context.Response.StatusCode = (int)failure; await context.Response.WriteAsJsonAsync(new { code = "CONTROLLED_PROVIDER_FAILURE" }); return; }
        if (command is not null)
        {
            if (Rules == 0 && command.PackageVersionId is null) { context.Response.StatusCode = 422; return; }
            if (Original is not null && Original != command) { context.Response.StatusCode = 409; return; }
            context.Response.StatusCode = Original is null ? 201 : 200; Original ??= command; await context.Response.WriteAsJsonAsync(Invoice()); return;
        }
        var source = Guid.Parse(path[(path.LastIndexOf('/') + 1)..]);
        if (Original?.MembershipFeeObligationId != source || Original.TenantId != tenant) { context.Response.StatusCode = 404; return; }
        await context.Response.WriteAsJsonAsync(new { invoice = Invoice(), lines = Array.Empty<object>(), history = Array.Empty<object>() });
    }
    private object Invoice() => new { invoiceId, tenantId = Original!.TenantId, sourceType = "MEMBERSHIP_FEE", sourceId = Original.MembershipFeeObligationId,
        payerType = "COMPANY", payerId = Original.CompanyId, payeeType = "TENANT", payeeId = Original.TenantId, dueAt = Original.DueAt, status = "ISSUED" };
    internal string Mint(string service = "company-membership-service", string scope = "billing.membership-fee.read", string issuer = Issuer,
        string audience = "billing-payment-service", string kid = Kid, int ttl = 120, RSA? key = null)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = new Dictionary<string, object>
            { ["sub"] = service, ["service"] = service, ["scope"] = scope, ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + ttl },
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(key ?? Key) { KeyId = kid, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
    }
    public void Dispose() { server.Dispose(); Key.Dispose(); }
}

public sealed class TrustedBillingTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ProductionClientAndSigner_AcceptedByBillingCompatibleHost_CreateRetryConflictRecoveryAnd422()
    {
        using var host = new TrustedBillingHost(); using var client = host.Client();
        var input = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(2));
        host.Rules = 1; var created = await client.CreateAsync(input, default); Assert.Equal(created.InvoiceId, (await client.CreateAsync(input, default)).InvoiceId);
        Assert.Equal("BILLING_OBLIGATION_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(input with { CompanyId = Guid.NewGuid() }, default))).Code);
        Assert.Equal(created, await client.FindBySourceAsync(input.TenantId, input.MembershipFeeObligationId, default));
        Assert.Null(await client.FindBySourceAsync(input.TenantId, Guid.NewGuid(), default));
        host.Rules = 0; Assert.Equal("BILLING_RULE_UNAVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(input, default))).Code);
        foreach (var status in new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable })
        {
            host.Failure = status;
            Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => client.CreateAsync(input, default))).Status);
        }
        Assert.True(host.VerifiedCalls >= 9);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task TrustedHost_RejectsWrongSignatureKidIssuerAudienceLifetimeScopeServiceAndIdentityHeaders()
    {
        using var host = new TrustedBillingHost(); using var wrong = RSA.Create(2048); using var http = host.Http();
        var path = $"/api/billing/invoices/by-source/MEMBERSHIP_FEE/{Guid.NewGuid()}?tenantId={Guid.NewGuid()}";
        foreach (var (token, expected) in new[] { (host.Mint(key: wrong), 401), (host.Mint(kid: "wrong"), 401), (host.Mint(issuer: "wrong"), 401),
            (host.Mint(audience: "wrong"), 401), (host.Mint(ttl: 301), 401), (host.Mint(scope: "billing.membership-fee.create"), 403), (host.Mint(service: "wrong-service"), 403) })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path); request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request); Assert.Equal(expected, (int)response.StatusCode);
        }
        using var headers = new HttpRequestMessage(HttpMethod.Get, path); headers.Headers.Add("X-Role", "ASSOCIATION_ADMIN"); headers.Headers.Add("X-Service", "company-membership-service");
        using var denied = await http.SendAsync(headers); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode); Assert.Equal(0, host.VerifiedCalls);
    }
}
[Collection("PostgreSQL")]
public sealed class TrustedBillingApprovalTests(PostgreSqlFixture fixture)
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task OwnerPurchase_UsesVerifiedBillingAndSeparateObligation()
    {
        foreach (var rules in new[] { 0, 1 })
        {
            await using var db = await fixture.CreateDatabaseAsync(); using var host = new TrustedBillingHost { Rules = rules }; using var client = host.Client();
            await using var api = new BusinessApi(db, billing: client); var s = new MembershipScenario(); await s.SeedAsync(db, api);
            var package = await s.PackageAsync(api); var app = await s.CreateAsync(api);
            app = await api.PostAsync<MembershipApplicationView>(MembershipScenario.Application(app.Application.ApplicationId) + "/submit", new { version = app.Application.Version }, s.Owner);
            var approved = await api.PostAsync<MembershipApprovalResult>(s.Review(app.Application.ApplicationId) + "/approve", new { version = app.Application.Version }, s.Admin);
            Assert.Equal(MembershipStatus.PENDING_FEE, approved.Membership.Status); Assert.Null(approved.Membership.BillingInvoiceId); Assert.Null(host.Original);
            var purchase = await api.PostAsync<PackagePurchaseResult>($"/api/companies/{s.Company.CompanyId}/memberships/{approved.Membership.MembershipId}/package-subscriptions", new { packageVersionId = package.CurrentVersionId, clientRequestId = Guid.NewGuid() }, s.Owner);
            Assert.Equal(purchase.Purchase.Subscription.SubscriptionId, host.Original!.MembershipFeeObligationId);
            Assert.NotEqual(app.Application.ApplicationId, host.Original.MembershipFeeObligationId);
            Assert.Equal(package.CurrentVersionId, host.Original.PackageVersionId); Assert.Null(approved.Membership.ActivatedAt);
            Assert.True(host.VerifiedCalls > 0);

        }
    }
}
