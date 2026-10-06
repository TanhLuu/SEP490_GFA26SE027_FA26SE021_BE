using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.GetCompanyMemberOffer;

public sealed class GetCompanyMemberOfferQueryHandler(MemberOfferService offers) : IRequestHandler<GetCompanyMemberOfferQuery, MemberOfferView>
{
    public Task<MemberOfferView> Handle(GetCompanyMemberOfferQuery request, CancellationToken cancellationToken)
        => offers.OwnerGetAsync(request.CompanyId, request.MembershipId, request.OfferId, cancellationToken);
}
