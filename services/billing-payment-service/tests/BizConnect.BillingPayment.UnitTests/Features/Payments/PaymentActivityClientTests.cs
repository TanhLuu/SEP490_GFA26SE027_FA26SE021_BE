using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Payments;

public sealed class PaymentActivityClientTests
{
    [Theory]
    [InlineData("ACTIVE", null)]
    [InlineData("SUSPENDED", "PAYER_ON_HOLD")]
    [InlineData("PENDING_VERIFICATION", "PAYER_ON_HOLD")]
    [InlineData("DEACTIVATED", "PAYMENT_ACTIVITY_UNAVAILABLE")]
    public async Task CompanyActivity_UsesOnlyCurrentCompanyStatuses(string status, string? expectedError)
    {
        using var http = new HttpClient(new ActivityResponse("ACTIVE", status));
        var client = new PaymentActivityClient(http, Configuration(), TimeProvider.System);
        var invoice = new Invoice { TenantId = Guid.NewGuid(), PayerType = PayerType.COMPANY,
            PayerId = Guid.NewGuid(), SourceType = InvoiceSourceType.MEMBERSHIP_FEE };

        if (expectedError is null)
            await client.EnsureAsync(invoice, default);
        else
        {
            var error = await Assert.ThrowsAsync<BillingException>(() => client.EnsureAsync(invoice, default));
            Assert.Equal(expectedError, error.Code);
        }
    }

    [Theory]
    [InlineData("ACTIVE")]
    [InlineData("SUSPENDED")]
    [InlineData("DEACTIVATED")]
    [InlineData("PENDING_VERIFICATION")]
    [InlineData("PENDING")]
    [InlineData("PROVISIONING")]
    [InlineData("CLOSING")]
    [InlineData("CLOSED")]
    public async Task TenantActivity_PreservesExistingDecisions(string status)
    {
        using var http = new HttpClient(new ActivityResponse(status, "ACTIVE"));
        var client = new PaymentActivityClient(http, Configuration(), TimeProvider.System);

        if (status == "ACTIVE")
            await client.EnsureTenantAsync(Guid.NewGuid(), default);
        else
        {
            var error = await Assert.ThrowsAsync<BillingException>(() => client.EnsureTenantAsync(Guid.NewGuid(), default));
            Assert.Equal("TENANT_ON_HOLD", error.Code);
        }
    }

    private static IConfiguration Configuration()
    {
        using var key = RSA.Create(2048);
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ActivityAuthorities:PlatformBaseUrl"] = "https://platform.test/",
            ["ActivityAuthorities:PlatformAllowedAuthority"] = "platform.test",
            ["ActivityAuthorities:CompanyBaseUrl"] = "https://company.test/",
            ["ActivityAuthorities:CompanyAllowedAuthority"] = "company.test",
            ["BillingActivityAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem(),
            ["BillingActivityAuthentication:KeyId"] = "test-key",
            ["BillingActivityAuthentication:Issuer"] = "billing-payment-service"
        }).Build();
    }

    private sealed class ActivityResponse(string tenantStatus, string companyStatus) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var id = Guid.Parse(uri.AbsolutePath.Split('/')[^2]);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { resourceId = id, version = 1,
                    status = uri.Host == "company.test" ? companyStatus : tenantStatus })
            });
        }
    }
}
