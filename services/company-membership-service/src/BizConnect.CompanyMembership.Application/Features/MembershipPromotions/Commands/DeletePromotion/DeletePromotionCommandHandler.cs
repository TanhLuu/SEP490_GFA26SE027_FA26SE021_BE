using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
public sealed class DeletePromotionCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator) : MembershipPromotionContext(store, actor, clock, queries, mediator), IRequestHandler<DeletePromotionCommand, bool>
{
    public Task<bool> Handle(DeletePromotionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PromotionId;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await PromotionAsync(tenantId, id, ct);
            Rules.Require(promotion.StartsAt > clock.GetUtcNow() && await RedemptionsAsync(id, ct) == 0, 409, "PROMOTION_ALREADY_STARTED");
            store.Remove(promotion);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
