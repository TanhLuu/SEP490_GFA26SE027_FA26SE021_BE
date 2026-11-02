using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Voting;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
public sealed class CreateVotingSessionCommandHandler(IVotingStore repository, ICurrentActor actor, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IVotingFeatureGate feature) : IRequestHandler<CreateVotingSessionCommand, VotingDto>
{
    public async Task<VotingDto> Handle(CreateVotingSessionCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var request = message.Request;
        await RequireManagementAsync(tenant, CommunityPermissions.VOTING_MANAGE, ct);
        var session = VotingSessionRules.Create(tenant, actor.AccountId!.Value, request.Configuration(), clock.GetUtcNow());
        await repository.CreateAsync(session, ct);
        return VotingDto.From(session);
    }

    private async Task RequireManagementAsync(Guid tenantId, string permission, CancellationToken ct, bool historicalRead = false)
    {
        // No unit ownership exists in the canonical schema: never pass a caller-provided unit.
        authorizer.EnsureTenantPermission(tenantId, permission);
        if (!historicalRead)
            await RequireVotingEnabledAsync(tenantId, ct);
    }

    private async Task RequireVotingEnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await feature.IsEnabledAsync(tenantId, ct))
            throw new ForbiddenException();
    }
}
