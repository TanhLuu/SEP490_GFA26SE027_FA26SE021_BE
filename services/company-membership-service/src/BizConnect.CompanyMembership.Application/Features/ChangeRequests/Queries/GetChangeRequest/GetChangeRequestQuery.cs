using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.ChangeRequests.Queries.GetChangeRequest;

public sealed record GetChangeRequestQuery(Guid ScopeId, Guid MembershipId, Guid RequestId, bool Owner) : IQuery<MembershipChangeRequest>;
