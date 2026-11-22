using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
public sealed class EndPromotionCommandHandler(MembershipPromotionActions actions, ICompanyDataStore store, TimeProvider clock) : IRequestHandler<EndPromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(EndPromotionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PromotionId;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await actions.PromotionAsync(tenantId, id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(MembershipPackagePromotionRules.Running(promotion, now), 409, "PROMOTION_NOT_RUNNING");
            promotion.EndedAt = now;
            promotion.UpdatedAt = now;
            await store.SaveAsync(ct);
            var used = await actions.RedemptionsAsync(id, ct);
            return new PromotionView(promotion, MembershipPackagePromotionRules.State(promotion, used, now), used);
        }, ct);
    }
}
