using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListCompanyMemberOffers;

public sealed class ListCompanyMemberOffersQueryHandler(MemberOfferService offers) : IRequestHandler<ListCompanyMemberOffersQuery, MembershipPage<MemberOfferView>>
{
    public Task<MembershipPage<MemberOfferView>> Handle(ListCompanyMemberOffersQuery request, CancellationToken cancellationToken)
        => offers.OwnerListAsync(request.CompanyId, request.MembershipId, request.PageNumber, request.PageSize, cancellationToken);
}
