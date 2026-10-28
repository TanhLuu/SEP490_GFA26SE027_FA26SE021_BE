using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record RenewMembershipPackageInput(Guid ExpectedPackageVersionId, Guid ExpectedSubscriptionId, Guid ClientRequestId);
public sealed record ChangeMembershipPackageInput(Guid PackageVersionId, Guid ClientRequestId, bool AcceptRemainingTimeLoss = false);
public sealed record ApplyMembershipPackageInput(bool AcceptRemainingTimeLoss = false);
public sealed record MembershipRenewalPreview(Guid SubscriptionId, MembershipPackageVersion CurrentConfiguration,
    MembershipPackageVersion RenewalConfiguration, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PriceChanged, bool BenefitsChanged);

public sealed partial class MembershipPackageService
{
    private async Task<MembershipPackageSubscription?> ReferenceAsync(Guid membership, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == membership && x.Status == PackageSubscriptionStatus.PAID, ct);
        var current = paid.Where(x => x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now).ToArray();
        Rules.Require(current.Length <= 1, 409, "OVERLAPPING_PACKAGE_TERMS");
        return current.SingleOrDefault() ?? paid.Where(x => (x.ReplacedAt ?? x.EndsAt) <= now)
            .OrderByDescending(x => x.ReplacedAt ?? x.EndsAt).ThenByDescending(x => x.StartsAt).FirstOrDefault();
    }

    private async Task ValidateOperationAsync(Membership member, MembershipPackageVersion offer,
        MembershipPackageOperation operation, Guid? expectedSubscriptionId, CancellationToken ct)
    {
        var reference = await ReferenceAsync(member.MembershipId, ct);
        var now = clock.GetUtcNow();
        var effective = reference is { ReplacedAt: null } && reference.StartsAt <= now && reference.EndsAt > now;
        if (operation == MembershipPackageOperation.PURCHASE)
            Rules.Require(!effective, 409, "USE_RENEWAL_OR_CHANGE_PLAN");
        else if (operation == MembershipPackageOperation.RENEW)
            Rules.Require(reference is not null && reference.SubscriptionId == expectedSubscriptionId
                && reference.PackageVersionId != Guid.Empty && offer.PackageId ==
                    (await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == reference.PackageVersionId, ct))?.PackageId,
                409, "RENEWAL_PREVIEW_CHANGED");
        else
            Rules.Require(effective && member.Status == MembershipStatus.ACTIVE && reference!.PackageVersionId != offer.PackageVersionId,
                409, "PACKAGE_CHANGE_NOT_ALLOWED");
    }

    public async Task<MembershipRenewalPreview> RenewalPreviewAsync(Guid company, Guid memberId, CancellationToken ct)
    {
        var original = await OwnerAsync(company, memberId, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await store.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Require(member.Status is MembershipStatus.ACTIVE or MembershipStatus.EXPIRED, 409, "MEMBERSHIP_PURCHASE_NOT_ALLOWED");
            await MembershipRules.TenantAsync(tenants, member.TenantId, ct);
            Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null, 409, "COMPANY_NOT_ACTIVE");
            var now = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId
                && (x.Status == PackageSubscriptionStatus.PENDING || x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt > now), ct) is null,
                409, "SCHEDULED_PACKAGE_PURCHASE_EXISTS");
            var term = await ReferenceAsync(memberId, ct) ?? throw new BusinessException(409, "NO_PAID_PACKAGE_TO_RENEW");
            var current = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            var package = await store.FindAsync<MembershipPackage>(x => x.PackageId == current.PackageId && x.TenantId == member.TenantId, ct);
            Rules.Require(package?.Status == ActiveStatus.ACTIVE, 409, "PACKAGE_RENEWAL_UNAVAILABLE");
            var target = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == package!.CurrentVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_RENEWAL_UNAVAILABLE");
            var start = term.ReplacedAt == null && term.EndsAt > now ? term.EndsAt!.Value : now;
            var changed = current.AiQuestionsPerMonth != target.AiQuestionsPerMonth || current.ConnectionRequestsPerMonth != target.ConnectionRequestsPerMonth
                || current.MeetingRequestsPerMonth != target.MeetingRequestsPerMonth || current.MaxOpenBusinessNeeds != target.MaxOpenBusinessNeeds;
            return new MembershipRenewalPreview(term.SubscriptionId, current, target, start, PackageTermRules.End(start, target.BillingCycle), current.Price != target.Price, changed);
        }, ct);
    }

    public Task<PackagePurchaseResult> RenewAsync(Guid company, Guid memberId, RenewMembershipPackageInput input, CancellationToken ct)
    {
        Rules.Require(input.ExpectedSubscriptionId != Guid.Empty, 400, "RENEWAL_PREVIEW_REQUIRED");
        return PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.ExpectedPackageVersionId, ClientRequestId = input.ClientRequestId },
            MembershipPackageOperation.RENEW, input.ExpectedSubscriptionId, ct);
    }

    public Task<PackagePurchaseResult> ChangePlanAsync(Guid company, Guid memberId, ChangeMembershipPackageInput input, CancellationToken ct)
    {
        Rules.Require(input.AcceptRemainingTimeLoss, 400, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        return PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.PackageVersionId, ClientRequestId = input.ClientRequestId },
            MembershipPackageOperation.CHANGE_PLAN, null, ct);
    }

    public async Task<PackageSubscriptionView> ActivateNowAsync(Guid company, Guid memberId, Guid subscriptionId, ApplyMembershipPackageInput input, CancellationToken ct)
    {
        Rules.Require(input.AcceptRemainingTimeLoss, 400, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        var original = await OwnerAsync(company, memberId, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await store.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            await MembershipRules.TenantAsync(tenants, member.TenantId, ct);
            Rules.Require(member.Status == MembershipStatus.ACTIVE && await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null,
                409, "PACKAGE_CHANGE_NOT_ALLOWED");
            var term = await store.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            Rules.Require(term.MembershipId == memberId && term.Status == PackageSubscriptionStatus.PAID && term.ReplacedAt == null && term.BillingInvoiceId != null,
                409, "PAID_PACKAGE_REQUIRED");
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            if (member.BillingInvoiceId == term.BillingInvoiceId && term.StartsAt <= clock.GetUtcNow()) return new PackageSubscriptionView(term, offer);
            var reference = await ReferenceAsync(memberId, ct);
            Rules.Require(reference is { ReplacedAt: null } && reference.StartsAt <= clock.GetUtcNow() && reference.EndsAt > clock.GetUtcNow(),
                409, "PACKAGE_CHANGE_NOT_ALLOWED");
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PENDING, ct) is null,
                409, "PENDING_PACKAGE_PURCHASE_EXISTS");
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            MembershipBillingRules.Correlate(invoice, new(term.SubscriptionId, member.TenantId, company, offer.PackageId, term.DueAt,
                offer.PackageVersionId, offer.Price, offer.BillingCycle, term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId));
            Rules.Require(invoice.Status == "PAID" && invoice.InvoiceId == term.BillingInvoiceId, 409, "PAID_PACKAGE_REQUIRED");
            var future = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PAID
                && x.ReplacedAt == null && x.StartsAt > clock.GetUtcNow(), ct);
            Rules.Require(future.OrderBy(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault()?.SubscriptionId == subscriptionId,
                409, "EARLIEST_PREPAID_PACKAGE_REQUIRED");
            await MembershipPackageTransitions.ApplyNowAsync(store, member, term, offer, clock.GetUtcNow(), "BUYER_APPLIED_PREPAID_TERM", ct);
            await store.SaveAsync(ct);
            return new PackageSubscriptionView(term, offer);
        }, ct);
    }
}

internal static class MembershipPackageTransitions
{
    public static async Task ApplyNowAsync(ICompanyStore store, Membership member, MembershipPackageSubscription target,
        MembershipPackageVersion offer, DateTimeOffset now, string source, CancellationToken ct)
    {
        var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null, ct);
        foreach (var old in paid.Where(x => x.SubscriptionId != target.SubscriptionId && x.StartsAt <= now && x.EndsAt > now))
        {
            var current = await store.LockPackageSubscriptionAsync(old.SubscriptionId, ct) ?? throw new BusinessException(409, "PACKAGE_TERM_CHANGED");
            current.ReplacedAt = now;
        }
        target.StartsAt = now; target.EndsAt = PackageTermRules.End(now, offer.BillingCycle); target.Status = PackageSubscriptionStatus.PAID;
        var lastEnd = target.EndsAt.Value;
        // Older data can contain several prepaid terms. Preserve every paid cycle in chronological order.
        foreach (var next in paid.Where(x => x.SubscriptionId != target.SubscriptionId && x.StartsAt > now).OrderBy(x => x.StartsAt).ThenBy(x => x.SubscriptionId))
        {
            var queued = await store.LockPackageSubscriptionAsync(next.SubscriptionId, ct) ?? throw new BusinessException(409, "PACKAGE_TERM_CHANGED");
            var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == queued.PackageVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            queued.StartsAt = lastEnd; queued.EndsAt = PackageTermRules.End(lastEnd, version.BillingCycle); lastEnd = queued.EndsAt.Value;
        }
        member.PackageId = offer.PackageId; member.BillingInvoiceId = target.BillingInvoiceId;
        member.EndsAt = lastEnd; member.UpdatedAt = now; store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_APPLIED_IMMEDIATELY", member.Status, null, now, source));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1",
            new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, target.SubscriptionId, target.PackageVersionId, member.EndsAt }, now));
    }
}
