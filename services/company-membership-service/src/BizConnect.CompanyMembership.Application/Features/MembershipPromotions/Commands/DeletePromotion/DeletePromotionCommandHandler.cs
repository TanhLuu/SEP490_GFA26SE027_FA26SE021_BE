using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
public sealed class DeletePromotionCommandHandler(MembershipPromotionActions actions, ICompanyDataStore store, TimeProvider clock) : IRequestHandler<DeletePromotionCommand, bool>
{
    public Task<bool> Handle(DeletePromotionCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PromotionId;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await actions.PromotionAsync(tenantId, id, ct);
            Rules.Require(promotion.StartsAt > clock.GetUtcNow() && await actions.RedemptionsAsync(id, ct) == 0, 409, "PROMOTION_ALREADY_STARTED");
            store.Remove(promotion);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
