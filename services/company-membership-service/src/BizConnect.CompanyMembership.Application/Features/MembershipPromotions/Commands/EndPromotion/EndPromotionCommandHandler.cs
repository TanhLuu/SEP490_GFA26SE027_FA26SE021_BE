using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
public sealed class EndPromotionCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<EndPromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(EndPromotionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PromotionId;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await PromotionAsync(tenantId, id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(PromotionRules.Running(promotion, now), 409, "PROMOTION_NOT_RUNNING");
            promotion.EndedAt = now;
            promotion.UpdatedAt = now;
            await store.SaveAsync(ct);
            var used = await RedemptionsAsync(id, ct);
            return new PromotionView(promotion, PromotionRules.State(promotion, used, now), used);
        }, ct);
    }
}
