using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class PaymentActivityTests
{
    [Theory]
    [InlineData("ACTIVE", "ACTIVE", null)]
    [InlineData("SUSPENDED", "ACTIVE", "TENANT_ON_HOLD")]
    [InlineData("ACTIVE", "SUSPENDED", "PAYER_ON_HOLD")]
    [InlineData("UNKNOWN", "ACTIVE", "PAYMENT_ACTIVITY_UNAVAILABLE")]
    [InlineData("ACTIVE", "UNKNOWN", "PAYMENT_ACTIVITY_UNAVAILABLE")]
    public async Task Current_owner_state_controls_new_payment(string tenant, string company, string? error)
    {
        using var setup = new Setup(tenant, company);
        var invoice = new Invoice { TenantId = setup.Tenant, PayerType = PayerType.COMPANY, PayerId = setup.Company };
        if (error is null) await setup.Client.EnsureAsync(invoice, default);
        else Assert.Equal(error, (await Assert.ThrowsAsync<BillingException>(() => setup.Client.EnsureAsync(invoice, default))).Code);
        Assert.True(setup.Calls > 0);
    }
    [Theory]
    [InlineData("PENDING")]
    [InlineData("PROVISIONING")]
    public async Task Initial_platform_payment_is_allowed_before_activation(string state)
    {
        using var setup = new Setup(state, "ACTIVE");
        await setup.Client.EnsureAsync(new Invoice { TenantId = setup.Tenant, SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION }, default);
        Assert.Equal(1, setup.Calls);
    }
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Wrong_resource_or_unavailable_owner_fails_closed(bool wrongId, bool unavailable)
    {
        using var setup = new Setup("ACTIVE", "ACTIVE", wrongId, unavailable);
        var error = await Assert.ThrowsAsync<BillingException>(() => setup.Client.EnsureTenantAsync(setup.Tenant, default));
        Assert.Equal(503, error.Status); Assert.Equal("PAYMENT_ACTIVITY_UNAVAILABLE", error.Code);
    }
    private sealed class Setup : IDisposable
    {
        private readonly RSA rsa = RSA.Create(2048);
        private readonly HttpClient http;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public int Calls { get; private set; }
        public PaymentActivityClient Client { get; }
        public Setup(string tenantState, string companyState, bool wrongId = false, bool unavailable = false)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
                ["ActivityAuthorities:PlatformBaseUrl"] = "https://platform.test/", ["ActivityAuthorities:PlatformAllowedAuthority"] = "platform.test",
                ["ActivityAuthorities:CompanyBaseUrl"] = "https://company.test/", ["ActivityAuthorities:CompanyAllowedAuthority"] = "company.test",
                ["BillingActivityAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem(),
                ["BillingActivityAuthentication:KeyId"] = "test", ["BillingActivityAuthentication:Issuer"] = "billing.test"
            }).Build();
            http = new(new Handler(async request => {
                Calls++;
                var platform = request.RequestUri!.Host == "platform.test";
                var id = platform ? Tenant : Company;
                Assert.Equal($"/api/internal/payments/{(platform ? "tenants" : "companies")}/{id:D}/activity", request.RequestUri.AbsolutePath);
                var validation = await new JsonWebTokenHandler().ValidateTokenAsync(request.Headers.Authorization!.Parameter, new() {
                    IssuerSigningKey = new RsaSecurityKey(rsa), ValidIssuer = "billing.test",
                    ValidAudience = platform ? "platform-tenant-service" : "company-membership-service",
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidateLifetime = true
                });
                Assert.True(validation.IsValid);
                var token = Assert.IsType<JsonWebToken>(validation.SecurityToken);
                Assert.Equal("billing-payment-service", token.Subject);
                Assert.Equal("payments.activity.read", token.GetPayloadValue<string>("scope"));
                Assert.Equal(id.ToString("D"), token.GetPayloadValue<string>("resource_id"));
                return new(unavailable ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK) {
                    Content = JsonContent.Create(new { resourceId = wrongId ? Guid.NewGuid() : id, version = 1, status = platform ? tenantState : companyState })
                };
            }));
            Client = new(http, config, TimeProvider.System);
        }
        public void Dispose() { http.Dispose(); rsa.Dispose(); }
    }
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request);
    }
}
