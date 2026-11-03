using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.PromotionApplicable;
public sealed class PromotionApplicableQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<PromotionApplicableQuery, MembershipPackagePromotion?>
{
    public async Task<MembershipPackagePromotion?> Handle(PromotionApplicableQuery request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var packageId = request.packageId;
        var kind = request.kind;
        var now = request.now;
        var candidates = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId && x.EndedAt == null && x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var promotion in candidates.Where(x => PromotionRules.AppliesTo(x, kind)))
            if (promotion.RedemptionLimit is not { } limit || await RedemptionsAsync(promotion.PromotionId, ct) < limit)
                return promotion;
        return null;
    }
}
