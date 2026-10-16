using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;

public sealed class ListPromotionsQueryHandler(MembershipPromotionService promotions) : IRequestHandler<ListPromotionsQuery, IReadOnlyList<PromotionView>>
{
    public Task<IReadOnlyList<PromotionView>> Handle(ListPromotionsQuery request, CancellationToken cancellationToken)
        => promotions.ListAsync(request.TenantId, request.PackageId, cancellationToken);
}
