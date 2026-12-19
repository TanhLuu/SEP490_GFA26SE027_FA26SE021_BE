using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

/// <summary>The optimisations change how fast and how often sources are read, never what a member is classified as.</summary>
// SigningKey keeps one key for the process: the classes that sign with their own key must not run at the same time.
[Collection("signing-key")]
public sealed class EngagementPerformanceTests
{
    private static (FakeFacts Facts, EngagementMember[] Roster, Guid Down) Association(int members)
    {
        var facts = new FakeFacts { Delay = TimeSpan.FromMilliseconds(20) };
        for (var i = 0; i < members; i++)
            if (i % 2 == 0) facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
            else facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));
        var roster = facts.Members.Keys.Select(id => new EngagementMember(TestData.Tenant, id, id)).ToArray();
        facts.Unavailable.Add(roster[3].CompanyId);
        return (facts, roster, roster[3].CompanyId);
    }

    private static async Task<(EngagementEvaluationResult Result, FakeFlagStore Store, FakeFacts Facts, EngagementMember[] Roster, Guid Down)> Evaluate(
        EngagementEvaluationOptions? options)
    {
        var (facts, roster, down) = Association(12);
        var store = new FakeFlagStore();
        var result = await new EvaluateEngagementFlagsCommandHandler(new FakePackagePolicy(), new FakeRoster(roster), facts, new FakeClassifier(),
            store, new FakeAlerts(), new FixedClock(TestData.T0), options: options).Handle(new(TestData.Tenant), default);
        return (result, store, facts, roster, down);
    }

    [Fact]
    public async Task MembersAreReadAFewAtATimeWithTheSameResultsAsOneByOne()
    {
        var sequential = await Evaluate(null);
        var parallel = await Evaluate(new EngagementEvaluationOptions(4));

        Assert.Equal(1, sequential.Facts.MaxConcurrentReads);
        Assert.InRange(parallel.Facts.MaxConcurrentReads, 2, 4);
        foreach (var run in new[] { sequential, parallel })
        {
            Assert.Equal((12, 1), (run.Result.Members, run.Result.Skipped));
            Assert.Equal(6, run.Result.NeedsAttention);
            // Flags keep roster order and the unavailable member alone is skipped.
            Assert.Equal(run.Roster.Select(m => m.CompanyId).Where(id => id != run.Down), run.Store.Flags.Select(f => f.CompanyId));
        }
        Assert.Equal(sequential.Store.Flags.Select(f => (f.Classification, f.Probability)), parallel.Store.Flags.Select(f => (f.Classification, f.Probability)));
    }

    [Fact]
    public async Task TheRosterIsReusedForItsLifetimeAndAFailedReadIsNotKept()
    {
        var clock = new FixedClock(TestData.T0);
        var cache = new EngagementRosterCache(clock, TimeSpan.FromSeconds(30));
        var reads = 0;
        IReadOnlyList<EngagementMember> roster = [new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid())];
        Task<IReadOnlyList<EngagementMember>> Read() { reads++; return Task.FromResult(roster); }

        await cache.GetAsync(TestData.Tenant, Read);
        clock.Now = TestData.T0.AddSeconds(29);
        await cache.GetAsync(TestData.Tenant, Read);
        Assert.Equal(1, reads);

        clock.Now = TestData.T0.AddSeconds(30);
        await cache.GetAsync(TestData.Tenant, Read);
        Assert.Equal(2, reads);

        var other = Guid.NewGuid();
        await Assert.ThrowsAsync<InsightsFailure>(() => cache.GetAsync(other,
            () => throw new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_DEPENDENCY_UNAVAILABLE")));
        await cache.GetAsync(other, Read);
        Assert.Equal(3, reads);
    }

    [Fact]
    public async Task AZeroLifetimeReadsTheRosterEveryTime()
    {
        var cache = new EngagementRosterCache(new FixedClock(TestData.T0), TimeSpan.Zero);
        var reads = 0;
        Task<IReadOnlyList<EngagementMember>> Read() { reads++; return Task.FromResult<IReadOnlyList<EngagementMember>>([]); }

        await cache.GetAsync(TestData.Tenant, Read);
        await cache.GetAsync(TestData.Tenant, Read);

        Assert.Equal(2, reads);
    }

    [Fact]
    public void TheSigningKeyIsReadOnceAndReloadedWhenTheFileIsReplaced()
    {
        var path = Path.Combine(Path.GetTempPath(), $"insights-signing-{Guid.NewGuid():N}.pem");
        try
        {
            using (var first = RSA.Create(2048)) File.WriteAllText(path, first.ExportPkcs8PrivateKeyPem());
            var key = SigningKey.Get(path);
            Assert.Same(key, SigningKey.Get(path));

            using (var second = RSA.Create(3072)) File.WriteAllText(path, second.ExportPkcs8PrivateKeyPem());
            var rotated = SigningKey.Get(path);
            Assert.NotSame(key, rotated);
            Assert.Equal(3072, rotated.KeySize);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void AMissingOrWeakSigningKeyIsReportedAndNotKept()
    {
        var path = Path.Combine(Path.GetTempPath(), $"insights-signing-{Guid.NewGuid():N}.pem");
        Assert.Equal("SOURCE_SIGNING_NOT_CONFIGURED", Assert.Throws<InsightsFailure>(() => SigningKey.Get(path)).Code);
        try
        {
            using (var weak = RSA.Create(1024)) File.WriteAllText(path, weak.ExportPkcs8PrivateKeyPem());
            Assert.Equal("SOURCE_SIGNING_NOT_CONFIGURED", Assert.Throws<InsightsFailure>(() => SigningKey.Get(path)).Code);
        }
        finally { File.Delete(path); }
    }
}
