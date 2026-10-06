using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListCompanyChangeRequests;

public sealed record ListCompanyChangeRequestsQuery(Guid CompanyId, Guid MembershipId, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipChangeRequest>>;
