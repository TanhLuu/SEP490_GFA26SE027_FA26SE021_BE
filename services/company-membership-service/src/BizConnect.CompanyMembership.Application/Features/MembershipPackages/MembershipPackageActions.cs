using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public sealed class MembershipPackageActions(MembershipPromotionActions membershipPromotionActions, MembershipAllowanceActions membershipAllowanceActions, MembershipQuotaGuardActions membershipQuotaGuardActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, ITargetTenantValidation tenants, IMembershipStore memberships)
{
    /// <summary>How long a new package purchase invoice (and its PayOS link) stays payable.</summary>
    public static readonly TimeSpan PaymentWindow = TimeSpan.FromHours(1);
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly IBillingMembershipFeeClient billing = billing;
    private readonly ITargetTenantValidation tenants = tenants;
    private readonly IMembershipStore memberships = memberships;
    public async Task<MembershipPackageSubscription?> ReferenceAsync(Guid membership, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == membership && x.Status == PackageSubscriptionStatus.PAID, ct);
        var current = paid.Where(x => x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now).ToArray();
        Rules.Require(current.Length <= 1, 409, "OVERLAPPING_PACKAGE_TERMS");
        return current.SingleOrDefault() ?? paid.Where(x => (x.ReplacedAt ?? x.EndsAt) <= now).OrderByDescending(x => x.ReplacedAt ?? x.EndsAt).ThenByDescending(x => x.StartsAt).FirstOrDefault();
    }

    public async Task ValidateOperationAsync(Membership member, MembershipPackageVersion offer, MembershipPackageOperation operation, Guid? expectedSubscriptionId, CancellationToken ct)
    {
        var reference = await ReferenceAsync(member.MembershipId, ct);
        var now = clock.GetUtcNow();
        var effective = reference is { ReplacedAt: null } && reference.StartsAt <= now && reference.EndsAt > now;
        if (operation == MembershipPackageOperation.PURCHASE)
            Rules.Require(!effective, 409, "USE_RENEWAL_OR_CHANGE_PLAN");
        else if (operation == MembershipPackageOperation.RENEW)
            Rules.Require(member.Status != MembershipStatus.PENDING_FEE && reference is not null && reference.SubscriptionId == expectedSubscriptionId && reference.PackageVersionId != Guid.Empty && offer.PackageId == (await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == reference.PackageVersionId, ct))?.PackageId, 409, "RENEWAL_PREVIEW_CHANGED");
        else
            Rules.Require(effective && member.Status == MembershipStatus.ACTIVE && reference!.PackageVersionId != offer.PackageVersionId, 409, "PACKAGE_CHANGE_NOT_ALLOWED");
    }

    public async Task<Membership> OwnerAsync(Guid company, Guid memberId, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.MembershipId == memberId && x.CompanyId == company, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }

    public async Task<PackagePurchaseResult> PurchaseCoreAsync(Guid company, Guid memberId, PackagePurchaseInput input, MembershipPackageOperation operation, Guid? expectedSubscriptionId, CancellationToken ct)
    {
        var original = await OwnerAsync(company, memberId, ct);
        Rules.Require(input.ClientRequestId != Guid.Empty && input.PackageVersionId != Guid.Empty, 400, "INVALID_PACKAGE_PURCHASE");
        // Asked before anything is reserved: the association's account may have been locked after the package went on sale.
        // A repeated request only returns what it already created.
        var receivable = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.ClientRequestId == input.ClientRequestId, ct) is not null || await billing.CanReceiveAsync(original.TenantId, ct);
        IReadOnlyList<PackageChangeWarning> warnings = [];
        var term = await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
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
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == input.PackageVersionId, ct) ?? throw new BusinessException(404, "PACKAGE_VERSION_NOT_FOUND");
            var package = await store.FindAsync<MembershipPackage>(x => x.PackageId == offer.PackageId && x.TenantId == member.TenantId, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
            Rules.Require(package.Status == ActiveStatus.ACTIVE && package.CurrentVersionId == offer.PackageVersionId, 409, "PACKAGE_OFFER_NOT_AVAILABLE");
            Rules.Require(receivable, 409, "TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE");
            await ValidateOperationAsync(member, offer, operation, expectedSubscriptionId, ct);
            if (operation == MembershipPackageOperation.CHANGE_PLAN)
            {
                var usage = await membershipAllowanceActions.AllowanceReadUsageAsync(member.TenantId, member.CompanyId, ct);
                var limits = new Dictionary<string, long?>
                {
                    ["aiQuestionsPerMonth"] = offer.AiQuestionsPerMonth,
                    ["connectionRequestsPerMonth"] = offer.ConnectionRequestsPerMonth,
                    ["meetingRequestsPerMonth"] = offer.MeetingRequestsPerMonth,
                    ["maxOpenBusinessNeeds"] = offer.MaxOpenBusinessNeeds
                };
                warnings = usage.Allowances.Where(x => limits.GetValueOrDefault(x.FieldName)is { } limit && x.Used > limit).Select(x => new PackageChangeWarning(x.FieldName, x.Name, x.Used, limits[x.FieldName]!.Value)).ToArray();
            }

            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PENDING, ct)is null, 409, "PENDING_PACKAGE_PURCHASE_EXISTS");
            Rules.Require(member.Status != MembershipStatus.PENDING_FEE || member.BillingInvoiceId is null || await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.BillingInvoiceId == member.BillingInvoiceId, ct)is not null, 409, "EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT");
            // A prepaid next term occupies the next slot. It must start before
            // another purchase can be queued, regardless of the target package.
            var evaluatedAt = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt > evaluatedAt, ct)is null, 409, "SCHEDULED_PACKAGE_PURCHASE_EXISTS");
            if (member.Status == MembershipStatus.EXPIRED)
                await membershipQuotaGuardActions.QuotaEnsureAvailableAsync(member.TenantId, ct);
            // Persist and send identical PostgreSQL microsecond precision for invoice correlation.
            var clockNow = clock.GetUtcNow();
            var now = new DateTimeOffset(clockNow.UtcTicks - clockNow.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
            var kind = PurchaseKinds.Of(member, offer.PackageId);
            // The promotion running at this moment is frozen on the purchase; its later end or edit never reprices it.
            var promotion = await membershipPromotionActions.PromotionApplicableAsync(member.TenantId, offer.PackageId, kind, now, ct, member.MembershipId);
            var discount = promotion is null ? 0m : MembershipPackagePromotionRules.Discount(promotion, offer.Price);
            var payable = offer.Price - discount;
            Rules.Require(payable == decimal.Truncate(payable) && payable is >= 1000 and <= 50_000_000, 422, "PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED");
            var created = new MembershipPackageSubscription
            {
                SubscriptionId = Guid.NewGuid(),
                MembershipId = memberId,
                PackageVersionId = offer.PackageVersionId,
                ClientRequestId = input.ClientRequestId,
                DueAt = now.Add(PaymentWindow),
                CreatedAt = now,
                Operation = operation,
                PurchaseKind = kind,
                PromotionId = discount > 0 ? promotion!.PromotionId : null,
                PromotionName = discount > 0 ? promotion!.Name : null,
                DiscountAmount = discount
            };
            store.Add(created);
            if (member.Status == MembershipStatus.EXPIRED || member.Status == MembershipStatus.ACTIVE && member.EndsAt <= now)
            {
                member.Status = MembershipStatus.PENDING_FEE;
                member.UpdatedAt = now;
                store.Touch(member);
            }

            await store.SaveAsync(ct);
            return created;
        }, ct);
        return (await ProvisionAsync(original, term, ct))with
        {
            Warnings = warnings
        };
    }

    public async Task<PackageSubscriptionView> CancelCoreAsync(Membership original, Guid subscriptionId, string reason, Guid? by, bool notify, CancellationToken ct)
    {
        var memberId = original.MembershipId;
        var company = original.CompanyId;
        Rules.Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000, 400, "CANCELLATION_REASON_REQUIRED");
        var candidate = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        Rules.Require(candidate.Status is PackageSubscriptionStatus.PENDING or PackageSubscriptionStatus.VOID, 409, "PACKAGE_PURCHASE_NOT_PENDING");
        // Provisioning uses this same source. Replaying a delayed provision cannot reopen a void invoice.
        if (candidate.Status == PackageSubscriptionStatus.PENDING && candidate.BillingInvoiceId is null)
            await ProvisionAsync(original, candidate, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var term = await memberships.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            Rules.Require(term.MembershipId == memberId && member.CompanyId == company, 403, "PAYMENT_SOURCE_MISMATCH");
            Rules.Require(term.Status is PackageSubscriptionStatus.PENDING or PackageSubscriptionStatus.VOID, 409, "PACKAGE_PURCHASE_NOT_PENDING");
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            Rules.Require(term.BillingInvoiceId is not null, 409, "PACKAGE_INVOICE_NOT_READY");
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            MembershipBillingRules.Correlate(invoice, new(term.SubscriptionId, member.TenantId, company, offer.PackageId, term.DueAt, offer.PackageVersionId, offer.Price, offer.BillingCycle, term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId));
            Rules.Require(invoice.InvoiceId == term.BillingInvoiceId, 409, "BILLING_CORRELATION_CONFLICT");
            await billing.CancelAsync(member.TenantId, term.SubscriptionId, company, reason.Trim(), ct);
            var wasPending = term.Status == PackageSubscriptionStatus.PENDING;
            term.Status = PackageSubscriptionStatus.VOID;
            if (wasPending)
                await VoidedAsync(member, term.BillingInvoiceId, by, reason.Trim(), notify, ct);
            await store.SaveAsync(ct);
            return new PackageSubscriptionView(term, offer);
        }, ct);
    }

    /// <summary>State and history after a purchase ended unpaid; the business is told when someone else ended it.</summary>
    public async Task VoidedAsync(Membership member, Guid? invoiceId, Guid? by, string reason, bool notify, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var from = member.Status;
        await MembershipPackageTransitions.EndUnpaidAsync(store, member, invoiceId, now, ct);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_VOID", from, by, now, reason));
        if (notify)
            store.Add(MembershipBillingRules.Fact(member, MembershipNotifications.StatusChanged, new { member.MembershipId, member.TenantId, member.CompanyId, action = PackageVoidReasons.PurchaseVoidAction, reason, status = member.Status.ToString() }, now));
    }

    public async Task<PackagePurchaseResult> ProvisionAsync(Membership member, MembershipPackageSubscription term, CancellationToken ct)
    {
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
        if (term.BillingInvoiceId is not null)
            return new(new(term, offer), "PROVISIONED");
        Rules.Require(term.Status == PackageSubscriptionStatus.PENDING, 409, "PACKAGE_PURCHASE_NOT_PENDING");
        var request = new MembershipFeeInvoiceRequestV1(term.SubscriptionId, member.TenantId, member.CompanyId, offer.PackageId, term.DueAt, offer.PackageVersionId, offer.Price, offer.BillingCycle, term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId, offer.Name);
        try
        {
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? await billing.CreateAsync(request, ct);
            MembershipBillingRules.Correlate(invoice, request);
            return await store.SerializedAsync(member.TenantId, async () =>
            {
                var current = await memberships.LockMembershipAsync(member.MembershipId, member.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
                var purchase = await memberships.LockPackageSubscriptionAsync(term.SubscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
                Rules.Require(purchase.BillingInvoiceId is null || purchase.BillingInvoiceId == invoice.InvoiceId, 409, "BILLING_CORRELATION_CONFLICT");
                purchase.BillingInvoiceId = invoice.InvoiceId;
                // A renewal does not replace the invoice or conditions of an active paid term.
                if (current.Status == MembershipStatus.PENDING_FEE)
                {
                    current.BillingInvoiceId = invoice.InvoiceId;
                    current.PackageId = offer.PackageId;
                    store.Touch(current);
                }

                await store.SaveAsync(ct);
                return new PackagePurchaseResult(new(purchase, offer), "PROVISIONED");
            }, ct);
        }
        catch (BusinessException error)when (error.Code.StartsWith("BILLING_", StringComparison.Ordinal))
        {
            return new(new(term, offer), error.Code);
        }
    }

    /// <summary>Formerly the internal request PackageCancelCommand.</summary>
    public async Task<PackageSubscriptionView> PackageCancelAsync(Guid company, Guid memberId, Guid subscriptionId, CancellationToken ct){
        var original = await OwnerAsync(company, memberId, ct);
        return await CancelCoreAsync(original, subscriptionId, PackageVoidReasons.BuyerCancelled, actor.AccountId, false, ct);
    }
}
