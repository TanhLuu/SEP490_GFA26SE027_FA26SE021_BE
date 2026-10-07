using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Voting;

namespace BizConnect.CommunityEvent.IntegrationTests;

internal sealed class TestVotingBoundary : IVotingFeatureGate, IVotingEligibilityProvider, IVotingMembershipResolver
{
    public bool Enabled { get; set; } = true;
    public bool FeatureUnavailable { get; set; }
    public bool EligibilityUnavailable { get; set; }
    public bool MappingUnavailable { get; set; }
    public bool WrongMapping { get; set; }
    public Guid Member { get; set; } = Guid.NewGuid();
    public Guid[]? Eligible { get; set; }
    public Dictionary<Guid, Guid> AccountMemberships { get; } = [];
    public int SnapshotCalls;
    public Func<Task>? BeforeSnapshot { get; set; }
    public Func<Task>? BeforeMapping { get; set; }
    public VotingEligibilityRequest? LastCriteria { get; private set; }
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct)
    {
        if (FeatureUnavailable) throw new ExternalDependencyUnavailableException();
        return Task.FromResult(Enabled);
    }
    public async Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
    {
        Interlocked.Increment(ref SnapshotCalls);
        if (EligibilityUnavailable) throw new ExternalDependencyUnavailableException();
        LastCriteria = request;
        if (BeforeSnapshot is not null) await BeforeSnapshot();
        return Eligible ?? [Member];
    }
    public async Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        if (MappingUnavailable) throw new ExternalDependencyUnavailableException();
        if (BeforeMapping is not null) await BeforeMapping();
        return new(WrongMapping ? Guid.NewGuid() : tenantId, accountId, companyId, AccountMemberships.GetValueOrDefault(accountId, Member));
    }
}
