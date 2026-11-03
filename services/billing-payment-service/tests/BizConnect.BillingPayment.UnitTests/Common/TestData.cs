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

    public static PaymentChannel PayOsChannel(ActiveStatus status = ActiveStatus.ACTIVE, string code = "PAYOS") => new()
    {
        PaymentChannelId = Guid.NewGuid(), ProviderCode = PaymentProvider.PAYOS, Code = code, DisplayName = "PayOS",
        ChannelType = PaymentChannelType.ONLINE_GATEWAY, Status = status
    };

    /// <summary>Membership fee invoice: company pays the association, version 2.</summary>
    public static Invoice Membership(Guid tenant, Guid company, decimal total = 500000m, InvoiceStatus status = InvoiceStatus.ISSUED, DateTimeOffset? due = null) => new()
    {
        InvoiceId = Guid.NewGuid(), InvoiceNumber = "INV-2026-0001", TenantId = tenant,
        SourceType = InvoiceSourceType.MEMBERSHIP_FEE, SourceId = Guid.NewGuid(),
        PayerType = PayerType.COMPANY, PayerId = company, PayeeType = PayeeType.TENANT, PayeeId = tenant,
        Subtotal = total, TotalAmount = total, PaidAmount = status == InvoiceStatus.PAID ? total : 0, Status = status,
        IssuedAt = T0.AddDays(-1), DueAt = due ?? T0.AddDays(7), CreatedAt = T0.AddDays(-1), UpdatedAt = T0.AddDays(-1), Version = 2
    };

    /// <summary>Platform subscription invoice: association pays the platform, version 2.</summary>
    public static Invoice Platform(Guid tenant, decimal total = 2000000m) => new()
    {
        InvoiceId = Guid.NewGuid(), InvoiceNumber = "INV-2026-0100", TenantId = tenant,
        SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION, SourceId = Guid.NewGuid(),
        PayerType = PayerType.TENANT, PayerId = tenant, PayeeType = PayeeType.PLATFORM, PayeeId = null,
        Subtotal = total, TotalAmount = total, Status = InvoiceStatus.ISSUED,
        IssuedAt = T0.AddDays(-1), DueAt = T0.AddDays(7), CreatedAt = T0.AddDays(-1), UpdatedAt = T0.AddDays(-1), Version = 2
    };

    /// <summary>Association receiving account on merchant MERCHANT-T1.</summary>
    public static TenantPaymentConfiguration Configuration(Guid tenant, Guid channel, bool active = true, bool isDefault = true) => new()
    {
        TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = tenant, PaymentChannelId = channel,
        DestinationType = DestinationType.MERCHANT_ACCOUNT, DestinationReference = "MERCHANT-T1", SecretReference = "vault://payos/t1",
        VerificationMethod = VerificationMethod.WEBHOOK, IsDefault = isDefault, Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE,
        CreatedAt = T0.AddDays(-3), UpdatedAt = T0.AddDays(-3)
    };

    public static PaymentIntent Intent(Invoice invoice, Guid channel, PaymentIntentStatus status = PaymentIntentStatus.PENDING, long order = 123456) => new()
    {
        PaymentIntentId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, ClientRequestId = Guid.NewGuid(), PaymentChannelId = channel,
        RequestedAmount = invoice.TotalAmount, Status = status, DestinationReferenceSnapshot = "PLATFORM-CLIENT", ProviderReference = order.ToString(),
        CreatedAt = T0.AddMinutes(-10), UpdatedAt = T0.AddMinutes(-10)
    };

    /// <summary>An ACTIVE fee price (membership package or event) effective from 30 days ago.</summary>
    public static ChargeRule Rule(Guid tenant, ChargeType type, Guid source, decimal amount = 500000m, DateTimeOffset? to = null, ActiveStatus status = ActiveStatus.ACTIVE) => new()
    {
        ChargeRuleId = Guid.NewGuid(), TenantId = tenant, ChargeType = type, SourceRefId = source, Amount = amount, BillingCycle = BillingCycle.YEARLY,
        EffectiveFrom = T0.AddDays(-30), EffectiveTo = to, Status = status, CreatedAt = T0.AddDays(-30)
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
