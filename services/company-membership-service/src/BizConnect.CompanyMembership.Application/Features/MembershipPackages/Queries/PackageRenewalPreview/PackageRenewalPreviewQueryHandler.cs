using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
public sealed class PackageRenewalPreviewQueryHandler(MembershipPackageActions actions, ICompanyDataStore store, TimeProvider clock, ITargetTenantValidation tenants, IMembershipStore memberships) : IRequestHandler<PackageRenewalPreviewQuery, MembershipRenewalPreview>
{
    public async Task<MembershipRenewalPreview> Handle(PackageRenewalPreviewQuery request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var original = await actions.OwnerAsync(company, memberId, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            Rules.Require(member.Status is MembershipStatus.ACTIVE or MembershipStatus.EXPIRED, 409, "MEMBERSHIP_PURCHASE_NOT_ALLOWED");
            await MembershipRules.TenantAsync(tenants, member.TenantId, ct);
            Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct)is not null, 409, "COMPANY_NOT_ACTIVE");
            var now = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && (x.Status == PackageSubscriptionStatus.PENDING || x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt > now), ct)is null, 409, "SCHEDULED_PACKAGE_PURCHASE_EXISTS");
            var term = await actions.ReferenceAsync(memberId, ct) ?? throw new BusinessException(409, "NO_PAID_PACKAGE_TO_RENEW");
            var current = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            var package = await store.FindAsync<MembershipPackage>(x => x.PackageId == current.PackageId && x.TenantId == member.TenantId, ct);
            Rules.Require(package?.Status == ActiveStatus.ACTIVE, 409, "PACKAGE_RENEWAL_UNAVAILABLE");
            var target = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == package!.CurrentVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_RENEWAL_UNAVAILABLE");
            var start = term.ReplacedAt == null && term.EndsAt > now ? term.EndsAt!.Value : now;
            var changed = current.AiQuestionsPerMonth != target.AiQuestionsPerMonth || current.ConnectionRequestsPerMonth != target.ConnectionRequestsPerMonth || current.MeetingRequestsPerMonth != target.MeetingRequestsPerMonth || current.MaxOpenBusinessNeeds != target.MaxOpenBusinessNeeds;
            return new MembershipRenewalPreview(term.SubscriptionId, current, target, start, PackageTermRules.End(start, target.BillingCycle), current.Price != target.Price, changed);
        }, ct);
    }
}
