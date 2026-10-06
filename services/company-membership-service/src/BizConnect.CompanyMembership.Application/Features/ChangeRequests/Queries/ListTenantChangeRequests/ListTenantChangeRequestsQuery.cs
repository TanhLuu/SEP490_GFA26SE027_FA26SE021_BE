using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.ListTenantChangeRequests;

public sealed record ListTenantChangeRequestsQuery(Guid TenantId, Guid MembershipId, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipChangeRequest>>;
