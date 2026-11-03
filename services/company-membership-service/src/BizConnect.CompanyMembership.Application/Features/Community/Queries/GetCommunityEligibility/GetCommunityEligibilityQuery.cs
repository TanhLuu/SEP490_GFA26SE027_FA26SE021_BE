using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
public sealed record GetCommunityEligibilityQuery(Guid TenantId, EligibilityInput Input) : IQuery<EligibilityResult>;
