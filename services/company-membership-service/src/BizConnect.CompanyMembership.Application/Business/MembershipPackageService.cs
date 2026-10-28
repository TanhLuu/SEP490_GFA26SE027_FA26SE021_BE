using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class PackagePurchaseInput
{
    public Guid PackageVersionId { get; init; }
    public Guid ClientRequestId { get; init; }
}
public sealed record PackageSubscriptionView(MembershipPackageSubscription Subscription, MembershipPackageVersion PackageVersion);
public sealed record PackageChangeWarning(string FieldName, string Name, long Used, long TargetLimit);
public sealed record PackagePurchaseResult(PackageSubscriptionView Purchase, string InvoiceProvisioningStatus, IReadOnlyList<PackageChangeWarning>? Warnings = null);

/// <summary>Reasons recorded by the system itself when a pending purchase ends without the business asking.</summary>
public static class PackageVoidReasons
{
    public const string BuyerCancelled = "Doanh nghiệp hủy khoản mua chưa thanh toán";
    public const string AssociationCancelled = "Hiệp hội hủy khoản mua chưa thanh toán";
    public const string Overdue = "Quá hạn thanh toán";
    public const string BillingVoid = "Hóa đơn bị hủy tại hệ thống thanh toán";
    public const string PurchaseVoidAction = "PACKAGE_PURCHASE_VOID";
}

public static class PackageTermRules
{
    public static DateTimeOffset End(DateTimeOffset start, string cycle) => cycle switch
    {
        "MONTHLY" => BizConnect.Time.VietnamTime.AddMonths(start, 1),
        "YEARLY" => BizConnect.Time.VietnamTime.AddYears(start, 1),
        _ => throw new BusinessException(409, "INVALID_PACKAGE_CYCLE")
    };
}

public sealed partial class MembershipPackageService(ICompanyStore store, IBusinessActor actor, TimeProvider clock,
    IBillingMembershipFeeClient billing, MembershipQuotaGuard quota, ITargetTenantValidation tenants, MembershipPromotionService promotions,
    MembershipAllowanceService? allowances = null)
{
    private async Task<Membership> OwnerAsync(Guid company, Guid memberId, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.MembershipId == memberId && x.CompanyId == company, ct)
            ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    public async Task<IReadOnlyList<PackageSubscriptionView>> HistoryAsync(Guid company, Guid memberId, CancellationToken ct)
    {
        await OwnerAsync(company, memberId, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId, ct);
        var ids = terms.Select(x => x.PackageVersionId).ToArray();
        var versions = (await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct)).ToDictionary(x => x.PackageVersionId);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new PackageSubscriptionView(x, versions[x.PackageVersionId])).ToArray();
    }
    public async Task<PackagePurchaseResult> PurchaseAsync(Guid company, Guid memberId, PackagePurchaseInput input, CancellationToken ct)
        => await PurchaseCoreAsync(company, memberId, input, MembershipPackageOperation.PURCHASE, null, ct);

    private async Task<PackagePurchaseResult> PurchaseCoreAsync(Guid company, Guid memberId, PackagePurchaseInput input,
        MembershipPackageOperation operation, Guid? expectedSubscriptionId, CancellationToken ct)
    {
        var original = await OwnerAsync(company, memberId, ct);
        Rules.Require(input.ClientRequestId != Guid.Empty && input.PackageVersionId != Guid.Empty, 400, "INVALID_PACKAGE_PURCHASE");
        IReadOnlyList<PackageChangeWarning> warnings = [];
        var term = await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await store.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var existing = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.ClientRequestId == input.ClientRequestId, ct);
            if (existing is not null)
            {
                Rules.Require(existing.PackageVersionId == input.PackageVersionId && existing.Operation == operation, 409, "PURCHASE_IDEMPOTENCY_CONFLICT");
                return existing;
            }
            Rules.Require(member.Status is MembershipStatus.PENDING_FEE or MembershipStatus.ACTIVE or MembershipStatus.EXPIRED, 409, "MEMBERSHIP_PURCHASE_NOT_ALLOWED");
            await MembershipRules.TenantAsync(tenants, member.TenantId, ct);
            var business = await store.FindAsync<Company>(x => x.CompanyId == company, ct);
            Rules.Require(business?.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == input.PackageVersionId, ct)
                ?? throw new BusinessException(404, "PACKAGE_VERSION_NOT_FOUND");
            var package = await store.FindAsync<MembershipPackage>(x => x.PackageId == offer.PackageId && x.TenantId == member.TenantId, ct)
                ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
            Rules.Require(package.Status == ActiveStatus.ACTIVE && package.CurrentVersionId == offer.PackageVersionId, 409, "PACKAGE_OFFER_NOT_AVAILABLE");
            await ValidateOperationAsync(member, offer, operation, expectedSubscriptionId, ct);
            if (operation == MembershipPackageOperation.CHANGE_PLAN && allowances is not null)
            {
                var usage = await allowances.ReadUsageAsync(member.TenantId, member.CompanyId, ct);
                var limits = new Dictionary<string, long?> { ["aiQuestionsPerMonth"] = offer.AiQuestionsPerMonth,
                    ["connectionRequestsPerMonth"] = offer.ConnectionRequestsPerMonth, ["meetingRequestsPerMonth"] = offer.MeetingRequestsPerMonth,
                    ["maxOpenBusinessNeeds"] = offer.MaxOpenBusinessNeeds };
                warnings = usage.Allowances.Where(x => limits.GetValueOrDefault(x.FieldName) is { } limit && x.Used > limit)
                    .Select(x => new PackageChangeWarning(x.FieldName, x.Name, x.Used, limits[x.FieldName]!.Value)).ToArray();
            }
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PENDING, ct) is null, 409, "PENDING_PACKAGE_PURCHASE_EXISTS");
            Rules.Require(member.Status != MembershipStatus.PENDING_FEE || member.BillingInvoiceId is null ||
                await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.BillingInvoiceId == member.BillingInvoiceId, ct) is not null,
                409, "EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT");
            // A prepaid next term occupies the next slot. It must start before
            // another purchase can be queued, regardless of the target package.
            var evaluatedAt = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId
                && x.Status == PackageSubscriptionStatus.PAID && x.StartsAt > evaluatedAt, ct) is null, 409, "SCHEDULED_PACKAGE_PURCHASE_EXISTS");
            if (member.Status == MembershipStatus.EXPIRED) await quota.EnsureAvailableAsync(member.TenantId, ct);
            // Persist and send identical PostgreSQL microsecond precision for invoice correlation.
            var clockNow = clock.GetUtcNow();
            var now = new DateTimeOffset(clockNow.UtcTicks - clockNow.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            var kind = PurchaseKinds.Of(member, offer.PackageId);
            // The promotion running at this moment is frozen on the purchase; its later end or edit never reprices it.
            var promotion = await promotions.ApplicableAsync(member.TenantId, offer.PackageId, kind, now, ct);
            var discount = promotion is null ? 0m : PromotionRules.Discount(promotion, offer.Price);
            var payable = offer.Price - discount;
            Rules.Require(payable == decimal.Truncate(payable) && payable is >= 1000 and <= 50_000_000,
                422, "PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED");
            var created = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = memberId,
                PackageVersionId = offer.PackageVersionId, ClientRequestId = input.ClientRequestId, DueAt = now.AddDays(1), CreatedAt = now,
                Operation = operation,
                PurchaseKind = kind, PromotionId = discount > 0 ? promotion!.PromotionId : null,
                PromotionName = discount > 0 ? promotion!.Name : null, DiscountAmount = discount };
            store.Add(created);
            if (member.Status == MembershipStatus.EXPIRED || member.Status == MembershipStatus.ACTIVE && member.EndsAt <= now)
            { member.Status = MembershipStatus.PENDING_FEE; member.UpdatedAt = now; store.Touch(member); }
            await store.SaveAsync(ct);
            return created;
        }, ct);
        return (await ProvisionAsync(original, term, ct)) with { Warnings = warnings };
    }
    public async Task<PackagePurchaseResult> RetryAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct)
    {
        var member = await OwnerAsync(company, memberId, ct);
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct)
            ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        return await ProvisionAsync(member, term, ct);
    }
    public async Task<PackageSubscriptionView> CancelAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct)
    {
        var original = await OwnerAsync(company, memberId, ct);
        return await CancelCoreAsync(original, subscriptionId, PackageVoidReasons.BuyerCancelled, actor.AccountId, false, ct);
    }
    /// <summary>The association cancels a pending purchase of one of its own members (H4); the business is told why.</summary>
    public async Task<PackageSubscriptionView> AssociationCancelAsync(Guid tenant, Guid memberId, Guid subscriptionId, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        var original = await store.FindAsync<Membership>(x => x.MembershipId == memberId && x.TenantId == tenant, ct)
            ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        return await CancelCoreAsync(original, subscriptionId, PackageVoidReasons.AssociationCancelled, actor.AccountId, true, ct);
    }
    /// <summary>
    /// Ends a purchase left unpaid past its due date, exactly like the business cancelling it. Returns false when it is no
    /// longer due or PayOS already holds money for it: then the payment flow decides, never this cancellation.
    /// </summary>
    public async Task<bool> ExpireOverdueAsync(Guid subscriptionId, CancellationToken ct)
    {
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subscriptionId, ct);
        if (term is null || term.Status != PackageSubscriptionStatus.PENDING || term.DueAt > clock.GetUtcNow()) return false;
        var member = await store.FindAsync<Membership>(x => x.MembershipId == term.MembershipId, ct);
        if (member is null) return false;
        if (term.BillingInvoiceId is null && (await ProvisionAsync(member, term, ct)).InvoiceProvisioningStatus != "PROVISIONED")
        {
            // Billing never accepted this purchase: nothing can be paid, so it ends here.
            if (await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) is not null) return false;
            return await store.SerializedAsync(member.TenantId, async () =>
            {
                var locked = await store.LockMembershipAsync(member.MembershipId, member.TenantId, ct);
                var current = await store.LockPackageSubscriptionAsync(subscriptionId, ct);
                if (locked is null || current is null || current.Status != PackageSubscriptionStatus.PENDING || current.BillingInvoiceId is not null) return false;
                current.Status = PackageSubscriptionStatus.VOID;
                Voided(locked, null, PackageVoidReasons.Overdue, true);
                await store.SaveAsync(ct);
                return true;
            }, ct);
        }
        try { await CancelCoreAsync(member, subscriptionId, PackageVoidReasons.Overdue, null, true, ct); return true; }
        catch (BusinessException collected) when (collected.Code is "PACKAGE_PAYMENT_ALREADY_COLLECTED" or "PACKAGE_PURCHASE_NOT_PENDING")
        { return false; }
    }
    private async Task<PackageSubscriptionView> CancelCoreAsync(Membership original, Guid subscriptionId, string reason, Guid? by, bool notify, CancellationToken ct)
    {
        var memberId = original.MembershipId; var company = original.CompanyId;
        Rules.Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000, 400, "CANCELLATION_REASON_REQUIRED");
        var candidate = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct)
            ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        Rules.Require(candidate.Status is PackageSubscriptionStatus.PENDING or PackageSubscriptionStatus.VOID, 409, "PACKAGE_PURCHASE_NOT_PENDING");
        // Provisioning uses this same source. Replaying a delayed provision cannot reopen a void invoice.
        if (candidate.Status == PackageSubscriptionStatus.PENDING && candidate.BillingInvoiceId is null) await ProvisionAsync(original, candidate, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await store.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var term = await store.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            Rules.Require(term.MembershipId == memberId && member.CompanyId == company, 403, "PAYMENT_SOURCE_MISMATCH");
            Rules.Require(term.Status is PackageSubscriptionStatus.PENDING or PackageSubscriptionStatus.VOID, 409, "PACKAGE_PURCHASE_NOT_PENDING");
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            Rules.Require(term.BillingInvoiceId is not null, 409, "PACKAGE_INVOICE_NOT_READY");
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct)
                ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            MembershipBillingRules.Correlate(invoice, new(term.SubscriptionId, member.TenantId, company, offer.PackageId, term.DueAt,
                offer.PackageVersionId, offer.Price, offer.BillingCycle, term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId));
            Rules.Require(invoice.InvoiceId == term.BillingInvoiceId, 409, "BILLING_CORRELATION_CONFLICT");
            await billing.CancelAsync(member.TenantId, term.SubscriptionId, company, reason.Trim(), ct);
            var wasPending = term.Status == PackageSubscriptionStatus.PENDING;
            term.Status = PackageSubscriptionStatus.VOID;
            if (member.Status == MembershipStatus.PENDING_FEE && member.BillingInvoiceId == term.BillingInvoiceId)
            { member.BillingInvoiceId = null; member.UpdatedAt = clock.GetUtcNow(); store.Touch(member); }
            if (wasPending) Voided(member, by, reason.Trim(), notify);
            await store.SaveAsync(ct);
            return new PackageSubscriptionView(term, offer);
        }, ct);
    }
    /// <summary>History of a purchase that ended unpaid; the business is told when someone else ended it.</summary>
    private void Voided(Membership member, Guid? by, string reason, bool notify)
    {
        var now = clock.GetUtcNow();
        store.Add(MembershipBillingRules.History(member, "PACKAGE_VOID", member.Status, by, now, reason));
        if (notify)
            store.Add(MembershipBillingRules.Fact(member, MembershipNotifications.StatusChanged, new { member.MembershipId, member.TenantId,
                member.CompanyId, action = PackageVoidReasons.PurchaseVoidAction, reason, status = member.Status.ToString() }, now));
    }
    public async Task<PackageSubscriptionView> ReconcileAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct)
    {
        var member = await OwnerAsync(company, memberId, ct);
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct)
            ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        await new BillingInvoiceStatusHandler(store, clock, billing).ReconcilePurchaseAsync(term.SubscriptionId, ct);
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
            ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
        return new(term, offer);
    }
    private async Task<PackagePurchaseResult> ProvisionAsync(Membership member, MembershipPackageSubscription term, CancellationToken ct)
    {
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
            ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
        if (term.BillingInvoiceId is not null) return new(new(term, offer), "PROVISIONED");
        Rules.Require(term.Status == PackageSubscriptionStatus.PENDING, 409, "PACKAGE_PURCHASE_NOT_PENDING");
        var request = new MembershipFeeInvoiceRequestV1(term.SubscriptionId, member.TenantId, member.CompanyId, offer.PackageId,
            term.DueAt, offer.PackageVersionId, offer.Price, offer.BillingCycle,
            term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId);
        try
        {
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? await billing.CreateAsync(request, ct);
            MembershipBillingRules.Correlate(invoice, request);
            return await store.SerializedAsync(member.TenantId, async () =>
            {
                var current = await store.LockMembershipAsync(member.MembershipId, member.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
                var purchase = await store.LockPackageSubscriptionAsync(term.SubscriptionId, ct)
                    ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
                Rules.Require(purchase.BillingInvoiceId is null || purchase.BillingInvoiceId == invoice.InvoiceId, 409, "BILLING_CORRELATION_CONFLICT");
                purchase.BillingInvoiceId = invoice.InvoiceId;
                // A renewal does not replace the invoice or conditions of an active paid term.
                if (current.Status == MembershipStatus.PENDING_FEE) { current.BillingInvoiceId = invoice.InvoiceId; current.PackageId = offer.PackageId; store.Touch(current); }
                await store.SaveAsync(ct);
                return new PackagePurchaseResult(new(purchase, offer), "PROVISIONED");
            }, ct);
        }
        catch (BusinessException error) when (error.Code.StartsWith("BILLING_", StringComparison.Ordinal))
        { return new(new(term, offer), error.Code); }
    }
}
