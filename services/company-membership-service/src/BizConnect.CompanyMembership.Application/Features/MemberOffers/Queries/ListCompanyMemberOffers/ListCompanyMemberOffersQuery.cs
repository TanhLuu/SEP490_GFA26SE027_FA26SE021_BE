using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListCompanyMemberOffers;

public sealed record ListCompanyMemberOffersQuery(Guid CompanyId, Guid MembershipId, int PageNumber, int PageSize) : IQuery<MembershipPage<MemberOfferView>>;
