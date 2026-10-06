using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListTenantMemberOffers;

public sealed class ListTenantMemberOffersQueryHandler(MemberOfferService offers) : IRequestHandler<ListTenantMemberOffersQuery, MembershipPage<MemberOfferView>>
{
    public Task<MembershipPage<MemberOfferView>> Handle(ListTenantMemberOffersQuery request, CancellationToken cancellationToken)
        => offers.AssociationListAsync(request.TenantId, request.MembershipId, request.PageNumber, request.PageSize, cancellationToken);
}
