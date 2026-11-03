using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
public sealed record ListCompanyMembershipsQuery(Guid CompanyId, int PageNumber, int PageSize) : IQuery<MembershipPage<Membership>>;
