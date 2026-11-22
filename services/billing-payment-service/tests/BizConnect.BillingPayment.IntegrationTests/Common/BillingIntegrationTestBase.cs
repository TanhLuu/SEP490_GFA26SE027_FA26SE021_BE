using System.Net.Http.Headers;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Common;

[Collection(BillingPaymentTestCollection.Name)]
public abstract class BillingIntegrationTestBase : IAsyncLifetime
{
    protected BillingWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }

    protected BillingIntegrationTestBase(PostgreSqlFixture fixture)
    {
        Factory = new BillingWebApplicationFactory(fixture);
        Client = Factory.CreateClient();
    }

    public virtual async Task InitializeAsync()
    {
        await ResetDatabaseAsync();
    }

    public virtual Task DisposeAsync()
    {
        Client.Dispose();
        Factory.Dispose();
        return Task.CompletedTask;
    }

    protected async Task ResetDatabaseAsync()
    {
        TestBillingIdentityVerifier.Clear();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            SELECT set_config('app.tenant_scope', 'system', false);
            TRUNCATE TABLE "Invoice", "InvoiceStatusHistory", "PaymentIntent", "PaymentTransaction", "PaymentWebhookEvent", "PayoutAccount", "Receipt", "InboxMessage", "OutboxMessage" CASCADE;
        """);
    }

    protected void AuthenticateAs(BillingIdentity identity)
    {
        var token = TestBillingIdentityVerifier.Register(identity);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    protected async Task<PayoutAccount> SeedPayoutAccountAsync(Guid tenantId, ActiveStatus status = ActiveStatus.ACTIVE)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");

        var account = new PayoutAccount
        {
            PayoutAccountId = Guid.NewGuid(),
            ScopeType = "TENANT",
            TenantId = tenantId,
            MerchantId = TestPayOsSecretResolver.DefaultClientId,
            CredentialCiphertext = new byte[32],
            CredentialKeyVersion = "v1",
            Status = status,
            ReviewStatus = PayoutReviewStatus.APPROVED,
            BankBin = "970405",
            BankName = "Agribank",
            AccountNumber = "1234567890",
            AccountHolder = "CONG TY TNHH TEST",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            Version = Guid.NewGuid()
        };

        db.PayoutAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    protected async Task<Invoice> SeedInvoiceAsync(
        Guid tenantId,
        decimal amount = 100000m,
        InvoiceStatus status = InvoiceStatus.ISSUED,
        Guid? payerId = null,
        Guid? invoiceId = null)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");

        var id = invoiceId ?? Guid.NewGuid();
        var companyId = payerId ?? Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var invoice = new Invoice
        {
            InvoiceId = id,
            TenantId = tenantId,
            PayerType = PayerType.COMPANY,
            PayerId = companyId,
            PayeeType = PayeeType.TENANT,
            PayeeId = tenantId,
            SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
            SourceId = Guid.NewGuid(),
            InvoiceNumber = "INV-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            Subtotal = amount,
            DiscountAmount = 0,
            TotalAmount = amount,
            PaidAmount = status == InvoiceStatus.PAID ? amount : 0m,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
            IssuedAt = now,
            DueAt = now.AddDays(7),
            PaidAt = status == InvoiceStatus.PAID ? now : null,
            Version = 1
        };

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        return invoice;
    }

    protected async Task<PaymentIntent> SeedPaymentIntentAsync(
        Invoice invoice,
        PayoutAccount account,
        long orderCode = 123456789,
        PaymentIntentStatus status = PaymentIntentStatus.CREATED,
        Guid? clientRequestId = null)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.tenant_scope', 'system', false);");

        var now = DateTimeOffset.UtcNow;
        var intent = new PaymentIntent
        {
            PaymentIntentId = Guid.NewGuid(),
            InvoiceId = invoice.InvoiceId,
            PayoutAccountId = account.PayoutAccountId,
            DestinationReferenceSnapshot = TestPayOsSecretResolver.DefaultClientId,
            ClientRequestId = clientRequestId ?? Guid.NewGuid(),
            RequestedAmount = (long)invoice.TotalAmount,
            ProviderReference = orderCode.ToString(),
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = invoice.DueAt
        };

        db.PaymentIntents.Add(intent);
        await db.SaveChangesAsync();
        return intent;
    }
}
