using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;
namespace BizConnect.PlatformTenant.Application.Features.Community.Queries;
public sealed record VotingCapability(Guid TenantId, string CapabilityCode, bool IsEnabled, DateTimeOffset EvaluatedAt);
public interface IVotingCapabilityReader { Task<VotingCapability> ReadAsync(Guid tenantId, CancellationToken ct); }
public sealed record GetVotingCapabilityQuery(Guid TenantId) : IQuery<VotingCapability>;
public sealed class GetVotingCapabilityQueryHandler(IVotingCapabilityReader reader) : IRequestHandler<GetVotingCapabilityQuery, VotingCapability>
{
    public Task<VotingCapability> Handle(GetVotingCapabilityQuery query, CancellationToken ct) => reader.ReadAsync(query.TenantId, ct);
}
