

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class TenantSubscriptionRules
{
    public static TenantSubscription CreateInitial(
        Guid tenantId,
        Guid planVersionId,
        BillingPeriod billingPeriod,
        DateTimeOffset startsAt)
    {
        Guard.NotEmpty(tenantId, nameof(TenantSubscription.TenantId));
        Guard.NotEmpty(planVersionId, nameof(TenantSubscription.PlanVersionId));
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
    public static bool ConfirmVerifiedPayment(this TenantSubscription tenantSubscription, Guid invoiceId, DateTimeOffset verifiedAt)
    {
        Guard.NotEmpty(invoiceId, nameof(invoiceId));
        if (tenantSubscription.BillingInvoiceId.HasValue && tenantSubscription.BillingInvoiceId.Value != invoiceId)
        {
            throw new DomainValidationException(
                "The subscription is already associated with a different billing invoice.");
        }

        // Verified money already bound to this exact invoice is an acknowledgement, never a reactivation.
        if (tenantSubscription.BillingInvoiceId == invoiceId)
        {
            return false;
        }

        if (tenantSubscription.Status is not (TenantSubscriptionStatus.PENDING_PAYMENT
            or TenantSubscriptionStatus.ACTIVE))
        {
            throw new DomainValidationException(
                $"Payment cannot be confirmed while subscription status is {tenantSubscription.Status}.");
        }

        tenantSubscription.BillingInvoiceId = invoiceId;
        tenantSubscription.UpdatedAt = verifiedAt.ToUniversalTime();
        tenantSubscription.Version++;
        return true;
    }
    public static bool Activate(this TenantSubscription tenantSubscription, DateTimeOffset activationTime, BillingPeriod billingPeriod)
    {
        if (tenantSubscription.Operation != SubscriptionOperation.INITIAL)
        {
            throw new DomainValidationException("Future terms must use their planned effective period.");
        }
        if (tenantSubscription.Status == TenantSubscriptionStatus.ACTIVE)
        {
            return false;
        }

        if (tenantSubscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
        {
            throw new DomainValidationException(
                $"Subscription cannot be activated while status is {tenantSubscription.Status}.");
        }

        if (!tenantSubscription.BillingInvoiceId.HasValue)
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

        tenantSubscription.StartsAt = normalizedStart;
        tenantSubscription.EndsAt = normalizedEnd;
        tenantSubscription.Status = TenantSubscriptionStatus.ACTIVE;
        tenantSubscription.UpdatedAt = normalizedStart;
        tenantSubscription.Version++;
        return true;
    }
    public static TenantSubscription CreateNext(
        Guid tenantId, Guid planVersionId, BillingPeriod billingPeriod,
        DateTimeOffset startsAt, DateTimeOffset createdAt, SubscriptionOperation operation)
    {
        Guard.Defined(operation, nameof(TenantSubscription.Operation));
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
    public static bool IsCurrentAt(this TenantSubscription tenantSubscription, DateTimeOffset now) =>
        tenantSubscription.Status == TenantSubscriptionStatus.ACTIVE && tenantSubscription.StartsAt <= now && now < tenantSubscription.EndsAt;
    public static bool ActivateScheduled(this TenantSubscription tenantSubscription, DateTimeOffset now)
    {
        if (tenantSubscription.Status == TenantSubscriptionStatus.ACTIVE) return false;
        if (tenantSubscription.Operation == SubscriptionOperation.INITIAL
            || tenantSubscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT
            || !tenantSubscription.BillingInvoiceId.HasValue || now < tenantSubscription.StartsAt || now >= tenantSubscription.EndsAt)
        {
            throw new DomainValidationException("Only a verified future term within its planned period can activate.");
        }

        tenantSubscription.Status = TenantSubscriptionStatus.ACTIVE;
        tenantSubscription.UpdatedAt = now.ToUniversalTime();
        tenantSubscription.Version++;
        return true;
    }
    public static bool ActivatePaidReplacement(this TenantSubscription tenantSubscription, DateTimeOffset now, BillingPeriod billingPeriod)
    {
        if (tenantSubscription.Operation is not (SubscriptionOperation.CHANGE_PLAN or SubscriptionOperation.RENEW) || !tenantSubscription.BillingInvoiceId.HasValue)
            throw new DomainValidationException("Chỉ áp dụng ngay kỳ đổi gói hoặc gia hạn đã xác nhận thanh toán.");
        if (tenantSubscription.Status == TenantSubscriptionStatus.ACTIVE) return false;
        if (tenantSubscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT)
            throw new DomainValidationException("Kỳ đã thanh toán không còn chờ áp dụng.");
        tenantSubscription.StartsAt = now.ToUniversalTime();
        tenantSubscription.EndsAt = CalculateEndsAt(tenantSubscription.StartsAt, billingPeriod);
        tenantSubscription.Status = TenantSubscriptionStatus.ACTIVE;
        tenantSubscription.UpdatedAt = tenantSubscription.StartsAt;
        tenantSubscription.Version++;
        return true;
    }
    public static void EndForReplacement(this TenantSubscription tenantSubscription, DateTimeOffset now)
    {
        if (!tenantSubscription.IsCurrentAt(now))
            throw new DomainValidationException("Chỉ kết thúc sớm gói đang có hiệu lực.");
        // Preserve the purchased period and invoice; cancellation time records the actual early end.
        tenantSubscription.Status = TenantSubscriptionStatus.CANCELLED;
        tenantSubscription.CancelledAt = now.ToUniversalTime();
        tenantSubscription.UpdatedAt = tenantSubscription.CancelledAt.Value;
        tenantSubscription.Version++;
    }
    public static bool CancelUnpaidPurchase(this TenantSubscription tenantSubscription, DateTimeOffset now)
    {
        if (tenantSubscription.Status == TenantSubscriptionStatus.CANCELLED && !tenantSubscription.BillingInvoiceId.HasValue) return false;
        if (tenantSubscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || tenantSubscription.BillingInvoiceId.HasValue)
            throw new DomainValidationException("Chỉ hủy yêu cầu mua gói chưa xác nhận thanh toán.");
        tenantSubscription.Status = TenantSubscriptionStatus.CANCELLED;
        tenantSubscription.CancelledAt = now.ToUniversalTime();
        tenantSubscription.UpdatedAt = now.ToUniversalTime();
        tenantSubscription.Version++;
        return true;
    }
    public static bool FinishTerm(this TenantSubscription tenantSubscription, DateTimeOffset now)
    {
        if (tenantSubscription.Status is TenantSubscriptionStatus.EXPIRED or TenantSubscriptionStatus.CANCELLED) return false;
        if (now < tenantSubscription.EndsAt || (tenantSubscription.Status != TenantSubscriptionStatus.ACTIVE
            && (tenantSubscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || tenantSubscription.Operation == SubscriptionOperation.INITIAL)))
            throw new DomainValidationException("The term is not eligible to finish.");

        tenantSubscription.Status = TenantSubscriptionStatus.EXPIRED;
        tenantSubscription.UpdatedAt = now.ToUniversalTime();
        tenantSubscription.Version++;
        return true;
    }
}
