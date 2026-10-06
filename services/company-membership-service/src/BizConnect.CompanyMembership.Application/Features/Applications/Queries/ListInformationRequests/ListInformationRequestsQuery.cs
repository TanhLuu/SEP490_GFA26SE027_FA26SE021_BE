using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListInformationRequests;

public sealed record ListInformationRequestsQuery(Guid ApplicationId) : IQuery<IReadOnlyList<MembershipInformationRequest>>;
