using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;

public sealed record ListCompanyMembershipsQuery(Guid CompanyId, int PageNumber, int PageSize) : IQuery<MembershipPage<Membership>>;
