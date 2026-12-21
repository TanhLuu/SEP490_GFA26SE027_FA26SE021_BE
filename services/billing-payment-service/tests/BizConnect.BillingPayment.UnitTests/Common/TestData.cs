using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Common;

public static class TestData
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
}

public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public FixedClock() : this(TestData.T0) { }
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Signed-in callers.</summary>
public static class Who
{
    public static BillingIdentity SuperAdmin() => new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null);
    public static BillingIdentity Association(Guid tenant) => new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", tenant);
    public static BillingIdentity Custom(Guid tenant) => new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "CUSTOM", "TENANT", tenant);
    /// <summary>Association staff whose role holds the invoice read permission.</summary>
    public static BillingIdentity InvoiceStaff(Guid tenant) =>
        new(Guid.NewGuid(), "KE_TOAN", "CUSTOM", "TENANT", tenant, [BillingPermissions.InvoiceRead]);
    public static BillingIdentity Owner(Guid company) => new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company);

    public static BillingActor Actor(BillingIdentity? identity)
    {
        var actor = new BillingActor();
        if (identity is not null)
            actor.SetVerifiedIdentity(identity);
        return actor;
    }
}

public static class Make
{
    private static readonly DateTimeOffset T0 = TestData.T0;

    /// <summary>Payout account with readable fake keys (see FakeCipher); tenant null = platform.</summary>
    public static PayoutAccount Account(Guid? tenant, string merchant, ActiveStatus status = ActiveStatus.ACTIVE) => new()
    {
        PayoutAccountId = Guid.NewGuid(), ScopeType = tenant is null ? "PLATFORM" : "TENANT", TenantId = tenant, MerchantId = merchant,
        CredentialCiphertext = System.Text.Encoding.UTF8.GetBytes("api|checksum"), CredentialKeyVersion = "test-v1", Status = status,
        CreatedAt = T0.AddDays(-3), UpdatedAt = T0.AddDays(-3), Version = Guid.NewGuid()
    };

    /// <summary>Association account submitted for Super Admin review: not receiving yet.</summary>
    public static PayoutAccount Request(Guid tenant, string merchant)
    {
        var account = Account(tenant, merchant, ActiveStatus.INACTIVE);
        (account.ReviewStatus, account.SubmittedAt) = (PayoutReviewStatus.PENDING, T0.AddHours(-1));
        return account;
    }

    /// <summary>Membership fee invoice: company pays the association, version 2.</summary>
    public static Invoice Membership(Guid tenant, Guid company, decimal total = 500000m, InvoiceStatus status = InvoiceStatus.ISSUED, DateTimeOffset? due = null) => new()
    {
        InvoiceId = Guid.NewGuid(), InvoiceNumber = "INV-2026-0001", TenantId = tenant,
        SourceType = InvoiceSourceType.MEMBERSHIP_FEE, SourceId = Guid.NewGuid(),
        PayerType = PayerType.COMPANY, PayerId = company, PayeeType = PayeeType.TENANT, PayeeId = tenant,
        Description = "Membership fee", PriceSourceType = "MEMBERSHIP_PACKAGE_VERSION", PriceSourceId = Guid.NewGuid(),
        Subtotal = total, TotalAmount = total, PaidAmount = status == InvoiceStatus.PAID ? total : 0, Status = status,
        IssuedAt = T0.AddDays(-1), DueAt = due ?? T0.AddDays(7), CreatedAt = T0.AddDays(-1), UpdatedAt = T0.AddDays(-1), Version = 2
    };

    /// <summary>Platform subscription invoice: association pays the platform, version 2.</summary>
    public static Invoice Platform(Guid tenant, decimal total = 2000000m) => new()
    {
        InvoiceId = Guid.NewGuid(), InvoiceNumber = "INV-2026-0100", TenantId = tenant,
        SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION, SourceId = Guid.NewGuid(),
        PayerType = PayerType.TENANT, PayerId = tenant, PayeeType = PayeeType.PLATFORM, PayeeId = null,
        Description = "Platform subscription", PriceSourceType = "PLATFORM_PLAN_VERSION", PriceSourceId = Guid.NewGuid(),
        Subtotal = total, TotalAmount = total, Status = InvoiceStatus.ISSUED,
        IssuedAt = T0.AddDays(-1), DueAt = T0.AddDays(7), CreatedAt = T0.AddDays(-1), UpdatedAt = T0.AddDays(-1), Version = 2
    };

    /// <summary>Event fee invoice of one registration: company pays the association.</summary>
    public static Invoice EventFee(Guid tenant, Guid company, Guid registration, InvoiceStatus status = InvoiceStatus.ISSUED)
    {
        var invoice = Membership(tenant, company, 300000m, status);
        (invoice.SourceType, invoice.SourceId, invoice.PriceSourceType, invoice.Description) = (InvoiceSourceType.EVENT_FEE, registration, "EVENT", "Event fee");
        return invoice;
    }

    public static PaymentIntent Intent(Invoice invoice, Guid account, PaymentIntentStatus status = PaymentIntentStatus.PENDING, long order = 123456) => new()
    {
        PaymentIntentId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, ClientRequestId = Guid.NewGuid(), PayoutAccountId = account,
        RequestedAmount = invoice.TotalAmount, Status = status, DestinationReferenceSnapshot = "PLATFORM-CLIENT", ProviderReference = order.ToString(),
        CreatedAt = T0.AddMinutes(-10), UpdatedAt = T0.AddMinutes(-10)
    };

    public static PayOsPaymentState State(long order, decimal amount, string status, long paid = 0, string? reference = null) =>
        new(order, (long)amount, paid, status, reference, paid > 0 ? T0.AddMinutes(-1) : null);
}

public static class Expect
{
    public static async Task<BillingException> Failure(Func<Task> action, string code)
    {
        var error = await Assert.ThrowsAsync<BillingException>(action);
        Assert.Equal(code, error.Code);
        return error;
    }
}

/// <summary>Trusted internal callers of the billing service.</summary>
public static class Services
{
    public static BillingServiceActor Membership(Guid tenant) => Caller("company-membership-service", tenant, "billing.membership-fee.create");
    public static BillingServiceActor Events(Guid tenant) => Caller("community-event-service", tenant, "billing.event-fee.create");
    public static BillingServiceActor Platform(Guid tenant) => Caller("platform-tenant-service", tenant, "billing.platform-subscription.create");

    public static BillingServiceActor Caller(string service, Guid tenant, params string[] permissions)
    {
        var actor = new BillingServiceActor();
        actor.SetVerifiedIdentity(new BillingServiceIdentity(service, tenant, permissions));
        return actor;
    }
}
