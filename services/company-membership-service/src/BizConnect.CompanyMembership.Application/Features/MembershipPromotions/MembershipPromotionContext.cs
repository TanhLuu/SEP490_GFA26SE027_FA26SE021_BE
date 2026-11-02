using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public abstract class MembershipPromotionContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly MediatR.ISender mediator = mediator;
    protected Task<long> CountAsync(Guid id, CancellationToken ct) => queries.CountAsync<MembershipPackageSubscription>(x => x.PromotionId == id && x.Status != PackageSubscriptionStatus.VOID, ct);
    protected async Task<int> RedemptionsAsync(Guid id, CancellationToken ct) => (int)await CountAsync(id, ct);
    protected async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid packageId, CancellationToken ct)
    {
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == packageId, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        Rules.Require(package.Status == ActiveStatus.ACTIVE && package.CurrentVersionId != null && package.Price > 0, 409, "PACKAGE_NOT_ACTIVE");
        return package;
    }

    protected async Task<MembershipPackagePromotion> PromotionAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PromotionId == id, ct) ?? throw new BusinessException(404, "PROMOTION_NOT_FOUND");
    }

    protected async Task NoOverlapAsync(Guid tenantId, Guid packageId, Guid? self, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct)
    {
        var others = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId && (self == null || x.PromotionId != self), ct);
        Rules.Require(!others.Any(x => PromotionRules.Overlaps(x, startsAt, endsAt)), 409, "PROMOTION_PERIOD_OVERLAP");
    }
}
