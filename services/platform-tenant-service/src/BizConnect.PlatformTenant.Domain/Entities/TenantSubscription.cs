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


    public Guid? BillingInvoiceId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public SubscriptionOperation Operation { get; private set; }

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
            BillingPeriod.MONTHLY => BizConnect.Time.VietnamTime.AddMonths(startsAt, 1),
            BillingPeriod.YEARLY => BizConnect.Time.VietnamTime.AddYears(startsAt, 1),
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

        // Verified money already bound to this exact invoice is an acknowledgement, never a reactivation.
        if (BillingInvoiceId == invoiceId)
        {
            return false;
        }

        if (Status is not (TenantSubscriptionStatus.PENDING_PAYMENT
            or TenantSubscriptionStatus.ACTIVE))
        {
            throw new DomainValidationException(
                $"Payment cannot be confirmed while subscription status is {Status}.");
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
        if (operation == SubscriptionOperation.INITIAL || startsAt < createdAt)
        {
            throw new DomainValidationException("A future subscription cannot start before creation.");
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

    public bool ActivatePaidReplacement(DateTimeOffset now, BillingPeriod billingPeriod)
    {
        if (Operation is not (SubscriptionOperation.CHANGE_PLAN or SubscriptionOperation.RENEW) || !BillingInvoiceId.HasValue)
            throw new DomainValidationException("Chỉ áp dụng ngay kỳ đổi gói hoặc gia hạn đã xác nhận thanh toán.");
        if (Status == TenantSubscriptionStatus.ACTIVE) return false;
        if (Status != TenantSubscriptionStatus.PENDING_PAYMENT)
            throw new DomainValidationException("Kỳ đã thanh toán không còn chờ áp dụng.");
        StartsAt = now.ToUniversalTime();
        EndsAt = CalculateEndsAt(StartsAt, billingPeriod);
        Status = TenantSubscriptionStatus.ACTIVE;
        UpdatedAt = StartsAt;
        Version++;
        return true;
    }

    public void EndForReplacement(DateTimeOffset now)
    {
        if (!IsCurrentAt(now))
            throw new DomainValidationException("Chỉ kết thúc sớm gói đang có hiệu lực.");
        // Preserve the purchased period and invoice; cancellation time records the actual early end.
        Status = TenantSubscriptionStatus.CANCELLED;
        CancelledAt = now.ToUniversalTime();
        UpdatedAt = CancelledAt.Value;
        Version++;
    }

    public bool CancelUnpaidPurchase(DateTimeOffset now)
    {
        if (Status == TenantSubscriptionStatus.CANCELLED && !BillingInvoiceId.HasValue) return false;
        if (Status != TenantSubscriptionStatus.PENDING_PAYMENT || BillingInvoiceId.HasValue)
            throw new DomainValidationException("Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán.");
        Status = TenantSubscriptionStatus.CANCELLED;
        CancelledAt = now.ToUniversalTime();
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

        Status = TenantSubscriptionStatus.EXPIRED;
        UpdatedAt = now.ToUniversalTime();
        Version++;
        return true;
    }
}
