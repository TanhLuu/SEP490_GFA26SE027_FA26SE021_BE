using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.Community.Queries.GetVotingCapability;
public sealed record GetVotingCapabilityQuery(Guid TenantId) : IQuery<VotingCapability>;
