using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.GetCompanyMemberOffer;

public sealed record GetCompanyMemberOfferQuery(Guid CompanyId, Guid MembershipId, Guid OfferId) : IQuery<MemberOfferView>;
