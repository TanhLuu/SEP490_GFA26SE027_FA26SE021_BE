using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;

public sealed class SavePromotionCommandHandler(MembershipPromotionService promotions) : IRequestHandler<SavePromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(SavePromotionCommand request, CancellationToken cancellationToken)
        => request.PromotionId is { } id
            ? promotions.UpdateAsync(request.TenantId, id, request.Input, cancellationToken)
            : promotions.CreateAsync(request.TenantId, request.Input, cancellationToken);
}
