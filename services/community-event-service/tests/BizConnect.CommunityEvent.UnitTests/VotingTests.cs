using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain.Voting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class VotingTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Account = Guid.NewGuid(), Company = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 10, 0, 0, TimeSpan.FromHours(7));
    private static VotingConfiguration Config(string rule = "NONE", decimal? threshold = null) =>
        new("Election", null, Now.AddHours(-1), Now.AddHours(1), "PUBLISHED_AFTER_CLOSE", rule, threshold, [new("A"), new("B", 1)]);
    private static VotingSession Draft(string rule = "NONE", decimal? threshold = null) => VotingSession.Create(Tenant, Account, Config(rule, threshold), Now);

    [Fact]
    public void LifecyclePreservesScheduledTimesAndTerminalStates()
    {
        var session = Draft();
        Assert.Throws<VotingStateException>(() => session.Close(Now));
        Assert.Throws<VotingStateException>(() => session.Publish(Now));
        session.Open([], Now);
        Assert.Equal(Now.ToUniversalTime(), session.EligibilitySnapshottedAt);
        Assert.Throws<VotingStateException>(() => session.Publish(Now));
        session.Close(Now.AddMinutes(1));
        Assert.Equal(Now.AddHours(1), session.ClosesAt);
        Assert.Equal(Now.AddMinutes(1), session.ClosedAt);
        session.Publish(Now.AddMinutes(2));
        Assert.Equal(Now.AddMinutes(2), session.PublishedAt);
        Assert.Throws<VotingStateException>(() => session.Publish(Now));
        Assert.Throws<VotingStateException>(() => session.Open([], Now));
        Assert.Throws<VotingStateException>(() => session.Cancel());
        foreach (var open in new[] { false, true })
        {
            var cancelled = Draft();
            if (open) cancelled.Open([], Now);
            cancelled.Cancel();
            Assert.Throws<VotingStateException>(() => cancelled.Open([], Now));
            Assert.Throws<VotingStateException>(() => cancelled.Publish(Now));
        }
        var internalOnly = Draft();
        internalOnly.Update(Config() with { ResultVisibility = "INTERNAL_ONLY" });
        internalOnly.Open([], Now); internalOnly.Close(Now);
        Assert.Throws<VotingStateException>(() => internalOnly.Publish(Now));
    }

    [Fact]
    public void DecisionAndTimeConfigurationValidateAllRuleFamilies()
    {
        foreach (var rule in new[] { "NONE", "HIGHEST_VOTES", "SIMPLE_MAJORITY" })
        {
            Assert.Equal(rule, Draft(rule).DecisionRule);
            Assert.Throws<ArgumentException>(() => Draft(rule, 50));
        }
        foreach (var threshold in new decimal?[] { null, -1, 0, 100.01m, 66.666m })
            Assert.Throws<ArgumentException>(() => Draft("SUPERMAJORITY_PERCENT", threshold));
        foreach (var threshold in new[] { 0.01m, 50m, 66.67m, 100m })
            Assert.Equal(threshold, Draft("SUPERMAJORITY_PERCENT", threshold).ThresholdPercent);
        Assert.Throws<ArgumentException>(() => Draft("UNKNOWN"));
        foreach (var closes in new[] { Now.AddHours(-1), Now.AddHours(-2) })
            Assert.Throws<ArgumentException>(() => VotingSession.Create(Tenant, Account, Config() with { ClosesAt = closes }, Now));
    }

    [Fact]
    public void OptionsRequireTwoAtOpenAndAllConfigurationFreezes()
    {
        foreach (var options in new VotingOptionInput[][] { [], [new("Only")] })
        {
            var session = Draft(); session.Update(Config() with { Options = options });
            Assert.Throws<VotingStateException>(() => session.Open([], Now));
        }
        var valid = Draft();
        Assert.Throws<ArgumentException>(() => valid.Update(Config() with { Options = [new(" ")] }));
        valid.Update(Config() with { Title = "Updated" });
        valid.Open([], Now);
        Assert.Throws<VotingStateException>(() => valid.Update(Config()));
        valid.Close(Now);
        Assert.Throws<VotingStateException>(() => valid.Update(Config()));
    }

    [Fact]
    public void SnapshotDeduplicatesMembershipAndCreatesUnvotedParticipation()
    {
        var member = Guid.NewGuid();
        var snapshot = Draft().Open([member, member, Guid.NewGuid()], Now);
        Assert.Equal(2, snapshot.Count);
        Assert.All(snapshot, e =>
        {
            Assert.Equal(Now.ToUniversalTime(), e.CreatedAt);
            var p = VoteParticipation.Create(e.VoteEligibilityId);
            Assert.Equal(e.VoteEligibilityId, p.VoteEligibilityId);
            Assert.False(p.HasVoted); Assert.Null(p.VotedAt);
        });
        var invalid = Draft();
        Assert.Throws<ArgumentException>(() => invalid.Open([Guid.Empty], Now));
        Assert.Equal("DRAFT", invalid.Status);
    }

    [Fact]
    public void BallotAndParticipantContractsCannotCarryIdentityChoiceMapping()
    {
        Assert.Equal(new[] { "BallotId", "SubmittedAt", "VotingOptionId", "VotingSessionId" },
            typeof(Ballot).GetProperties().Select(p => p.Name).Order().ToArray());
        Assert.Equal(new[] { "Accepted", "VotedAt" }, typeof(VoteReceipt).GetProperties().Select(p => p.Name).Order().ToArray());
        Assert.Equal(new[] { "VotingOptionId" }, typeof(CastVoteRequest).GetProperties().Select(p => p.Name));
        Assert.DoesNotContain(typeof(VoteParticipation).GetProperties(), p => p.Name.Contains("Option"));
        Assert.DoesNotContain(typeof(VotingParticipationDto).GetProperties(), p => p.Name.Contains("Selected") || p.Name.Contains("Membership"));
    }

    [Fact]
    public void ResultsUseBallotDenominatorAndExplicitTieWithZeroSafety()
    {
        foreach (var rule in new[] { "NONE", "HIGHEST_VOTES", "SIMPLE_MAJORITY", "SUPERMAJORITY_PERCENT" })
        {
            var s = Draft(rule, rule == "SUPERMAJORITY_PERCENT" ? 60 : null);
            var ids = s.Options.Select(o => o.VotingOptionId).ToArray();
            var result = VotingResultCalculator.Calculate(s, 10, new Dictionary<Guid, long> { [ids[0]] = 3, [ids[1]] = 2 });
            Assert.Equal(50, result.TurnoutPercentage);
            Assert.Equal(60, result.Options.Single(o => o.VotingOptionId == ids[0]).Percentage);
            if (rule == "NONE") Assert.Null(result.Decision);
            else Assert.Equal(new[] { ids[0] }, result.Decision!.QualifyingOptionIds);
            var tie = VotingResultCalculator.Calculate(s, 10, new Dictionary<Guid, long> { [ids[0]] = 2, [ids[1]] = 2 });
            if (rule == "HIGHEST_VOTES") { Assert.True(tie.Decision!.IsTie); Assert.Equal(2, tie.Decision.QualifyingOptionIds.Count); }
            if (rule is "SIMPLE_MAJORITY" or "SUPERMAJORITY_PERCENT") Assert.Empty(tie.Decision!.QualifyingOptionIds);
            var empty = VotingResultCalculator.Calculate(s, 0, new Dictionary<Guid, long>());
            Assert.Equal(0, empty.TurnoutPercentage);
            Assert.All(empty.Options, o => Assert.Equal(0, o.Percentage));
            if (empty.Decision is not null) Assert.Empty(empty.Decision.QualifyingOptionIds);
        }
    }

    [Fact]
    public async Task AuthorizationRequiresTenantScopeFeatureAndTrustedRepresentation()
    {
        var boundary = new Boundary();
        VotingAccess Access(string role, string scope = "TENANT", bool permission = true, Guid? tenant = null)
        {
            var claims = new List<Claim> { new("sub", Account.ToString()), new("company_id", Company.ToString()),
                new("tenant_id", (tenant ?? Tenant).ToString()), new("role", role), new("scope_type", scope) };
            if (permission) claims.AddRange([new("permission", CommunityPermissions.VOTING_MANAGE), new("permission", CommunityPermissions.VOTING_CAST)]);
            var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
            return new(actor, new CommunityAccessAuthorizer(actor), boundary, boundary);
        }
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "CUSTOM" })
            await Access(role).ManagementAsync(Tenant, CommunityPermissions.VOTING_MANAGE, default);
        foreach (var denied in new[] { Access("CUSTOM", "UNIT"), Access("BUSINESS_OWNER"), Access("SUPER_ADMIN"),
            Access("CUSTOM", permission: false), Access("ASSOCIATION_ADMIN", tenant: Guid.NewGuid()) })
            await Assert.ThrowsAsync<ForbiddenException>(() => denied.ManagementAsync(Tenant, CommunityPermissions.VOTING_MANAGE, default));
        Assert.Equal(boundary.Member, await Access("BUSINESS_OWNER", permission: false).ParticipantAsync(Tenant, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Access("ASSOCIATION_ADMIN", permission: false).ParticipantAsync(Tenant, default));
        boundary.Enabled = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => Access("BUSINESS_OWNER").ParticipantAsync(Tenant, default));
        boundary.Enabled = true; boundary.WrongTenant = true;
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Access("BUSINESS_OWNER").ParticipantAsync(Tenant, default));
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => new UnavailableVotingBoundary().IsEnabledAsync(Tenant, default));
    }

    [Fact]
    public void CastRequiresOpenWindowAndOptionFromSameSession()
    {
        var s = Draft(); var option = s.Options.First().VotingOptionId;
        Assert.Throws<VotingStateException>(() => Ballot.Create(s, option, Now));
        s.Open([Guid.NewGuid()], Now);
        var ballot = Ballot.Create(s, option, Now);
        Assert.Equal(s.VotingSessionId, ballot.VotingSessionId);
        Assert.Throws<ArgumentException>(() => Ballot.Create(s, Draft().Options.First().VotingOptionId, Now));
        Assert.Throws<VotingStateException>(() => Ballot.Create(s, option, s.OpensAt.AddTicks(-1)));
        Assert.Throws<VotingStateException>(() => Ballot.Create(s, option, s.ClosesAt));
        s.Cancel();
        Assert.Throws<VotingStateException>(() => Ballot.Create(s, option, Now));
        // Missing snapshot and the atomic already-voted guard are exercised against the relational repository.
    }

    private sealed class Boundary : IVotingFeatureGate, IVotingMembershipResolver
    {
        public Guid Member { get; } = Guid.NewGuid();
        public bool Enabled { get; set; } = true;
        public bool WrongTenant { get; set; }
        public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(Enabled);
        public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult<VotingMembershipIdentity?>(new(WrongTenant ? Guid.NewGuid() : tenantId, accountId, companyId, Member));
    }
}
