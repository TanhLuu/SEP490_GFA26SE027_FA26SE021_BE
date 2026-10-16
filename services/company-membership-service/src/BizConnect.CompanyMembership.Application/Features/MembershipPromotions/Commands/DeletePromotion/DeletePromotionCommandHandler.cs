using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;

public sealed class DeletePromotionCommandHandler(MembershipPromotionService promotions) : IRequestHandler<DeletePromotionCommand, bool>
{
    public Task<bool> Handle(DeletePromotionCommand request, CancellationToken cancellationToken)
        => promotions.DeleteAsync(request.TenantId, request.PromotionId, cancellationToken);
}
