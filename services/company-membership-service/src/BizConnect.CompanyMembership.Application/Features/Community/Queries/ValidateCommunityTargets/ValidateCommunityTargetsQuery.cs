using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.ValidateCommunityTargets;
public sealed record ValidateCommunityTargetsQuery(Guid TenantId, IReadOnlyList<TypedTarget> Targets) : IQuery<TargetValidationResult>;
