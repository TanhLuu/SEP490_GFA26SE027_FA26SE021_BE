using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;
public sealed class SavePromotionCommandHandler(MembershipPromotionActions membershipPromotionActions) : IRequestHandler<SavePromotionCommand, PromotionView>
{
    public Task<PromotionView> Handle(SavePromotionCommand request, CancellationToken cancellationToken) => request.PromotionId is { } id ? membershipPromotionActions.PromotionUpdateAsync(request.TenantId, id, request.Input, cancellationToken) : membershipPromotionActions.PromotionCreateAsync(request.TenantId, request.Input, cancellationToken);
}
