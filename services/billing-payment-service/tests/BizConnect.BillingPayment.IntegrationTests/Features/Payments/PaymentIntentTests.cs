using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.IntegrationTests.Common;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Features.Payments;

[Trait("Flow", "MF02")]
public sealed class PaymentIntentTests(PostgreSqlFixture fixture) : BillingIntegrationTestBase(fixture)
{
    [Fact]
    public async Task CreatePaymentIntent_WhenPayoutAccountDisabled_Returns422TenantPaymentConfigNotAvailable()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var account = await SeedPayoutAccountAsync(tenantId, status: ActiveStatus.INACTIVE);
        var invoice = await SeedInvoiceAsync(tenantId, amount: 500000m, status: InvoiceStatus.ISSUED, payerId: companyId);

        AuthenticateAs(new BillingIdentity(
            AccountId: Guid.NewGuid(),
            RoleCode: "BUSINESS_OWNER",
            RoleKind: "SYSTEM",
            ScopeType: "COMPANY",
            ScopeId: companyId));

        var request = new CreatePaymentIntent(
            ClientRequestId: Guid.NewGuid(),
            ReturnPath: "/business/membership",
            ReturnOrigin: null);

        // Act
        var response = await Client.PostAsJsonAsync($"/api/billing/invoices/{invoice.InvoiceId}/payment-intents", request);

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(0, Factory.PayOsHandler.RequestCount);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        Assert.Empty(await db.PaymentIntents.ToListAsync());
        Assert.Empty(await db.PaymentTransactions.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Equal(InvoiceStatus.ISSUED, (await db.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId)).Status);
    }
}
