using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;
public sealed class SavePromotionCommandHandler(MediatR.ISender promotions) : IRequestHandler<SavePromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(SavePromotionCommand request, CancellationToken cancellationToken) => request.PromotionId is { } id ? promotions.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionUpdate.PromotionUpdateCommand(request.TenantId, id, request.Input), cancellationToken) : promotions.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionCreate.PromotionCreateCommand(request.TenantId, request.Input), cancellationToken);
}
