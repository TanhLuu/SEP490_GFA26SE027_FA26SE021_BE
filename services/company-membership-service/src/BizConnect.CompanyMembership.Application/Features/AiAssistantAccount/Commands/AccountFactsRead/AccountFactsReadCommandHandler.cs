using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;
public sealed class AccountFactsReadCommandHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient? billing, IPlatformMembershipQuota? platformQuota = null) : IRequestHandler<AccountFactsReadCommand, AiAssistantAccountSnapshot>
{
    public async Task<AiAssistantAccountSnapshot> Handle(AccountFactsReadCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var actor = request.actor;
        var scope = request.scope;
        var now = clock.GetUtcNow();
        if (await store.FindAsync<Company>(x => x.CompanyId == scope.CompanyId && x.Status == CompanyStatus.ACTIVE, ct)is null)
            throw new BusinessException(403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == scope.CompanyId && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct) ?? throw new BusinessException(403, "ACTIVE_MEMBERSHIP_REQUIRED");
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId, ct);
        var active = terms.Where(x => x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now).OrderByDescending(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault();
        var version = active is null ? null : await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == active.PackageVersionId, ct);
        var latest = terms.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.SubscriptionId).FirstOrDefault();
        string? status = null;
        if (latest?.BillingInvoiceId is not null && billing is not null)
        {
            // A failed optional lookup must not delay even a greeting for the
            // Billing client's entire timeout, or turn unknown into "unpaid".
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                var invoice = await billing.FindBySourceAsync(tenant, latest.SubscriptionId, deadline.Token);
                if (invoice is not null && invoice.TenantId == tenant && invoice.SourceType == "MEMBERSHIP_FEE" && invoice.SourceId == latest.SubscriptionId && invoice.InvoiceId == latest.BillingInvoiceId && invoice.PayerType == "COMPANY" && invoice.PayerId == scope.CompanyId && invoice.PayeeType == "TENANT" && invoice.PayeeId == tenant && invoice.Status is "DRAFT" or "ISSUED" or "PAID" or "VOID")
                    status = invoice.Status;
            }
            catch (BusinessException)
            { /* Unknown remains unknown. No projection-based payment assertion. */
            }
            catch (OperationCanceledException)when (!ct.IsCancellationRequested)
            {
            }
        }

        var name = version?.Name;
        if (name?.Length > 200)
            name = name[..200];
        var offers = new List<AiAssistantPackageOffer>();
        if (platformQuota is null)
            throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");
        var ceiling = await platformQuota.AiQuestionsAsync(tenant, ct);
        AiAssistantPackageOffer Offer(MembershipPackageVersion offer) => new(offer.Name, offer.Price, offer.BillingCycle, PackageAllowances.Rules.Select(rule =>
        {
            var limit = rule.Code == PackageAllowances.AiQuestions ? Math.Min(offer.AiQuestionsPerMonth ?? ceiling, ceiling) : rule.Limit(offer);
            return new AiAssistantPackageBenefit(rule.Code, rule.Name, rule.Unit, limit != 0, limit);
        }).ToArray());
        var packages = await store.ListAsync<MembershipPackage>(x => x.TenantId == tenant && x.Status == ActiveStatus.ACTIVE, ct);
        foreach (var package in packages.OrderBy(x => x.Name))
        {
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == package.CurrentVersionId, ct);
            if (offer is null)
                continue;
            offers.Add(Offer(offer));
        }

        // The version the member paid for: a package renamed or repriced later keeps its own name, so
        // matching the current offers by name would lose the member's benefits and price.
        return new(tenant, actor.ToString("D"), scope.CompanyId, now, "ACTIVE", member.EndsAt, name, status, active?.EndsAt, offers, version is null ? null : Offer(version));
    }
}
