using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MemberOffers.Queries.ListTenantMemberOffers;

public sealed record ListTenantMemberOffersQuery(Guid TenantId, Guid MembershipId, int PageNumber, int PageSize) : IQuery<MembershipPage<MemberOfferView>>;
