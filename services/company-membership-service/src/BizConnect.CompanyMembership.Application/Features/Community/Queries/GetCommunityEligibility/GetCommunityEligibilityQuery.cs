using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityEligibility;
public sealed record GetCommunityEligibilityQuery(Guid TenantId, EligibilityInput Input) : IQuery<EligibilityResult>;
