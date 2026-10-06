using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class TenantSubscription
{
    private TenantSubscription()
    {
    }

    public Guid SubscriptionId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid PlanVersionId { get; private set; }

    public TenantSubscriptionStatus Status { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public bool AutoRenew { get; private set; }

    public Guid? BillingInvoiceId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public SubscriptionOperation Operation { get; private set; }

    public bool CancelAtPeriodEnd { get; private set; }

    public string? CancellationReason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Tenant Tenant { get; private set; } = null!;

    public PlanVersion PlanVersion { get; private set; } = null!;

    public static TenantSubscription CreateInitial(
        Guid tenantId,
        Guid planVersionId,
        BillingPeriod billingPeriod,
        DateTimeOffset startsAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantId));
        Guard.NotEmpty(planVersionId, nameof(PlanVersionId));
        Guard.Defined(billingPeriod, nameof(BillingPeriod));
        var normalizedStart = startsAt.ToUniversalTime();
        var endsAt = CalculateEndsAt(normalizedStart, billingPeriod);
        if (endsAt <= normalizedStart)
        {
            throw new DomainValidationException("EndsAt must be later than StartsAt.");
        }

        return new TenantSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            TenantId = tenantId,
            PlanVersionId = planVersionId,
            Status = TenantSubscriptionStatus.PENDING_PAYMENT,
            StartsAt = normalizedStart,
            EndsAt = endsAt,
            AutoRenew = false,
            BillingInvoiceId = null,
            CreatedAt = normalizedStart,
            UpdatedAt = normalizedStart,
            Version = 1
        };
    }

    public static DateTimeOffset CalculateEndsAt(
        DateTimeOffset startsAt,
        BillingPeriod billingPeriod) =>
        Guard.Defined(billingPeriod, nameof(BillingPeriod)) switch
        {
            BillingPeriod.MONTHLY => startsAt.AddMonths(1),
            BillingPeriod.QUARTERLY => startsAt.AddMonths(3),
            BillingPeriod.YEARLY => startsAt.AddYears(1),
            _ => throw new DomainValidationException("BillingPeriod has an unsupported value.")
        };

    public bool ConfirmVerifiedPayment(Guid invoiceId, DateTimeOffset verifiedAt)
    {
        Guard.NotEmpty(invoiceId, nameof(invoiceId));
        if (BillingInvoiceId.HasValue && BillingInvoiceId.Value != invoiceId)
        {
            throw new DomainValidationException(
                "The subscription is already associated with a different billing invoice.");
        }

        if (Status is not (TenantSubscriptionStatus.PENDING_PAYMENT
            or TenantSubscriptionStatus.ACTIVE))
        {
            throw new DomainValidationException(
                $"Payment cannot be confirmed while subscription status is {Status}.");
        }

        if (BillingInvoiceId == invoiceId)
        {
            return false;
        }

        BillingInvoiceId = invoiceId;
        UpdatedAt = verifiedAt.ToUniversalTime();
        Version++;
        return true;
    }

    public bool Activate(DateTimeOffset activationTime, BillingPeriod billingPeriod)
    {
        if (Operation != SubscriptionOperation.INITIAL)
        {
            throw new DomainValidationException("Future terms must use their planned effective period.");
        }
        if (Status == TenantSubscriptionStatus.ACTIVE)
        {
            return false;
        }

        if (Status != TenantSubscriptionStatus.PENDING_PAYMENT)
        {
            throw new DomainValidationException(
                $"Subscription cannot be activated while status is {Status}.");
        }

        if (!BillingInvoiceId.HasValue)
        {
            throw new DomainValidationException(
                "A verified billing invoice is required before subscription activation.");
        }

        var normalizedStart = activationTime.ToUniversalTime();
        var normalizedEnd = CalculateEndsAt(normalizedStart, billingPeriod);
        if (normalizedEnd <= normalizedStart)
        {
            throw new DomainValidationException("EndsAt must be later than StartsAt.");
        }

        StartsAt = normalizedStart;
        EndsAt = normalizedEnd;
        Status = TenantSubscriptionStatus.ACTIVE;
        UpdatedAt = normalizedStart;
        Version++;
        return true;
    }

    public static TenantSubscription CreateNext(
        Guid tenantId, Guid planVersionId, BillingPeriod billingPeriod,
        DateTimeOffset startsAt, DateTimeOffset createdAt, SubscriptionOperation operation)
    {
        Guard.Defined(operation, nameof(Operation));
        if (operation == SubscriptionOperation.INITIAL || startsAt < createdAt || (operation == SubscriptionOperation.CHANGE_PLAN && startsAt == createdAt))
        {
            throw new DomainValidationException("A renewal cannot start before creation; a plan change must start after creation.");
        }

        var term = CreateInitial(tenantId, planVersionId, billingPeriod, startsAt);
        term.Operation = operation;
        term.CreatedAt = createdAt.ToUniversalTime();
        term.UpdatedAt = term.CreatedAt;
        return term;
    }

    public bool IsCurrentAt(DateTimeOffset now) =>
        Status == TenantSubscriptionStatus.ACTIVE && StartsAt <= now && now < EndsAt;

    public bool ActivateScheduled(DateTimeOffset now)
    {
        if (Status == TenantSubscriptionStatus.ACTIVE) return false;
        if (Operation == SubscriptionOperation.INITIAL
            || Status != TenantSubscriptionStatus.PENDING_PAYMENT
            || !BillingInvoiceId.HasValue || now < StartsAt || now >= EndsAt)
        {
            throw new DomainValidationException("Only a verified future term within its planned period can activate.");
        }

        Status = TenantSubscriptionStatus.ACTIVE;
        UpdatedAt = now.ToUniversalTime();
        Version++;
        return true;
    }

    public bool CancelAtEnd(string reason, DateTimeOffset now)
    {
        var normalizedReason = Guard.Required(reason, 2000, nameof(CancellationReason));
        if (Status == TenantSubscriptionStatus.CANCELLED || CancelAtPeriodEnd) return false;
        if (Status is not (TenantSubscriptionStatus.ACTIVE or TenantSubscriptionStatus.PENDING_PAYMENT))
            throw new DomainValidationException("Only active or pending subscriptions can be cancelled.");
        if (Status == TenantSubscriptionStatus.ACTIVE && now >= EndsAt)
            throw new DomainValidationException("The subscription period has already ended.");

        CancellationReason = normalizedReason;
        AutoRenew = false;
        if (Status == TenantSubscriptionStatus.PENDING_PAYMENT)
        {
            Status = TenantSubscriptionStatus.CANCELLED;
            CancelledAt = now.ToUniversalTime();
        }
        else CancelAtPeriodEnd = true;
        UpdatedAt = now.ToUniversalTime();
        Version++;
        return true;
    }

    public bool FinishTerm(DateTimeOffset now)
    {
        if (Status is TenantSubscriptionStatus.EXPIRED or TenantSubscriptionStatus.CANCELLED) return false;
        if (now < EndsAt || (Status != TenantSubscriptionStatus.ACTIVE
            && (Status != TenantSubscriptionStatus.PENDING_PAYMENT || Operation == SubscriptionOperation.INITIAL)))
            throw new DomainValidationException("The term is not eligible to finish.");

        Status = CancelAtPeriodEnd ? TenantSubscriptionStatus.CANCELLED : TenantSubscriptionStatus.EXPIRED;
        if (CancelAtPeriodEnd) CancelledAt = EndsAt;
        UpdatedAt = now.ToUniversalTime();
        Version++;
        return true;
    }
}
