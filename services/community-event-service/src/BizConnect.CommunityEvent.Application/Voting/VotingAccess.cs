using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;

namespace BizConnect.CommunityEvent.Application.Voting;

public interface IVotingFeatureGate
{
    Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct);
}
public interface IVotingEligibilityProvider
{
    Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct);
}
// A current representation mapping, not a fresh assessment of snapshot eligibility.
public sealed record VotingMembershipIdentity(Guid TenantId, Guid AccountId, Guid CompanyId, Guid MembershipId);
public interface IVotingMembershipResolver
{
    Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct);
}
public sealed class UnavailableVotingBoundary : IVotingFeatureGate, IVotingEligibilityProvider, IVotingMembershipResolver
{
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct) =>
        throw new ExternalDependencyUnavailableException();
    public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
        throw new ExternalDependencyUnavailableException();
}

public sealed class VotingAccess(ICurrentActor actor, ICommunityAccessAuthorizer authorizer,
    IVotingFeatureGate feature, IVotingMembershipResolver membership)
{
    public async Task ManagementAsync(Guid tenantId, string permission, CancellationToken ct, bool historicalRead = false)
    {
        // No unit ownership exists in the canonical schema: never pass a caller-provided unit.
        authorizer.EnsureTenantPermission(tenantId, permission);
        if (!historicalRead) await EnabledAsync(tenantId, ct);
    }
    public async Task<Guid> ParticipantAsync(Guid tenantId, CancellationToken ct, bool historicalRead = false)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new UnauthenticatedException();
        if (tenantId == Guid.Empty || actor.TenantId != tenantId || actor.CompanyId is null ||
            !(actor.Role == "BUSINESS_OWNER" || (actor.Role is "CUSTOM" or "ASSOCIATION_ADMIN" &&
                actor.Permissions.Contains(CommunityPermissions.VOTING_CAST)))) throw new ForbiddenException();
        if (!historicalRead) await EnabledAsync(tenantId, ct);
        var identity = await membership.ResolveAsync(tenantId, actor.AccountId.Value, actor.CompanyId.Value, ct);
        if (identity is null) throw new ForbiddenException();
        if (identity.TenantId != tenantId || identity.AccountId != actor.AccountId || identity.CompanyId != actor.CompanyId ||
            identity.MembershipId == Guid.Empty) throw new ExternalDependencyUnavailableException();
        return identity.MembershipId;
    }
    private async Task EnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await feature.IsEnabledAsync(tenantId, ct)) throw new ForbiddenException();
    }
}
