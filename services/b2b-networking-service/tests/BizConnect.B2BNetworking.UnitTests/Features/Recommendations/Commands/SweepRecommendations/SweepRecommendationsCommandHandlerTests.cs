using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.SweepRecommendations;

/// <summary>
/// The sweep creates lists for missing eligible subjects and marks existing lists dirty when their subject, owner
/// membership, candidate set, exclusions, post evidence, age or AI-off policy requires a recompute. It skips already
/// dirty lists, keeps current basic lists until the upgrade interval, and reports created and marked-dirty counts.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SweepRecommendationsCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private RecommendationKey Key => new(RecommendationKey.Need, _w.Need.BusinessNeedId, _w.Tenant);

    private string Expected() => MatchingText.CandidateSetVersion([_w.Partner], []);

    private RecommendationSetVersions Version(RecommendationKey key, string? candidateVersion, DateTimeOffset? generatedAt,
        bool dirty = false, long? subjectVersion = 1, RecommendationSubjectState? subject = null, bool noSubject = false) =>
        new(key, dirty, subjectVersion, candidateVersion, generatedAt,
            noSubject ? null : subject ?? new RecommendationSubjectState(_w.Owner, "ACTIVE", 1, "BUY", _w.Need.ExpiresAt));

    private Task<SweepRecommendationsResult> Sweep(IMatchingAvailability? availability = null,
        RecommendationRefreshOptions? options = null) =>
        new SweepRecommendationsCommandHandler(_w.Store, _w, _w.Limits, _w.Clock, options ?? new RecommendationRefreshOptions(), availability)
            .Handle(new(), default);

    private void ActiveOwner() => _w.Store.ActiveMembers.Add(_w.Owner);

    [Trait("Type", "N")]
    [Fact]
    public async Task MissingSetsCreateOnlyEligibleSubjects()
    {
        ActiveOwner();
        var expired = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        var paused = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        var noOwner = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        var notMember = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        var unbounded = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        _w.Store.Missing.AddRange(
        [
            new(Key, new(_w.Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1))),
            new(expired, new(_w.Owner, "ACTIVE", 1, "BUY", TestData.T0)),
            new(paused, new(_w.Owner, "PAUSED", 1, "BUY", TestData.T0.AddDays(1))),
            new(noOwner, new(null, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1))),
            new(notMember, new(Guid.NewGuid(), "ACTIVE", 1, "BUY", TestData.T0.AddDays(1))),
            new(unbounded, new(_w.Owner, "ACTIVE", 1, "BUY", null))
        ]);

        var result = await Sweep();

        Assert.Equal(1, result.Created);
        Assert.Equal(Key, Assert.Single(_w.Store.Created));
        Assert.Equal(0, result.MarkedDirty);
        Assert.Empty(_w.Store.MarkedDirty);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task ListAtMaxAgeBoundaryIsCleanAndOlderListIsDirty()
    {
        ActiveOwner();
        var generatedAt = TestData.T0.AddHours(-24);
        _w.Store.Versions.Add(Version(Key, Expected(), generatedAt));

        Assert.Equal(0, (await Sweep()).MarkedDirty);

        _w.Store.Versions[0] = Version(Key, Expected(), generatedAt.AddSeconds(-1));
        Assert.Equal(1, (await Sweep()).MarkedDirty);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task StalePostEvidenceMarksListDirtyDespiteMatchingHash()
    {
        ActiveOwner();
        var post = _w.Partner.Posts!.Single();
        _w.Store.Set = new(null, null, TestData.T0,
            [new RecommendedCompany(_w.Partner.CompanyId, 0.8, _w.Partner.SourceVersion, "LEXICAL_FTS", post.BusinessNeedId, 1)],
            _w.Need.Version, Expected());
        _w.Store.Versions.Add(Version(Key, Expected(), TestData.T0));

        var result = await Sweep();

        Assert.Equal(1, result.MarkedDirty);
        Assert.Equal(Key, Assert.Single(_w.Store.MarkedDirty));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AiOffMarksVerifiedListsDirtyButKeepsBasicLists()
    {
        ActiveOwner();
        var availability = new MatchingAvailability();
        await availability.TurnedOffAsync(null, _w.Clock.UtcNow, TimeSpan.FromSeconds(600), default);
        var verified = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        var basic = new RecommendationKey(RecommendationKey.Need, Guid.NewGuid(), _w.Tenant);
        _w.Store.Versions.Add(Version(verified, Expected(), TestData.T0));
        _w.Store.Versions.Add(Version(basic, MatchingText.BasicVersion(Expected()), TestData.T0));

        var result = await Sweep(availability);

        Assert.Equal(1, result.MarkedDirty);
        Assert.Equal(verified, Assert.Single(_w.Store.MarkedDirty));
    }
}
