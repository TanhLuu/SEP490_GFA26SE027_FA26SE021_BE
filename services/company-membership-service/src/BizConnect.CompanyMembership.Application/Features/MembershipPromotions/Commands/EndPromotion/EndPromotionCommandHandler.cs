using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;

public sealed class EndPromotionCommandHandler(MembershipPromotionService promotions) : IRequestHandler<EndPromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(EndPromotionCommand request, CancellationToken cancellationToken)
        => promotions.EndAsync(request.TenantId, request.PromotionId, cancellationToken);
}
