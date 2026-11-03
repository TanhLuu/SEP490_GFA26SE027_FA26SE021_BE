using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiEntitlements.Commands;

// FN-017-04 Synchronize AI entitlement snapshots
public sealed class SynchronizeAiEntitlementsTests
{
    private readonly FakeAiEntitlements _ai = new();
    private readonly TestClock _clock = new();
    private AiEntitlementsActions Actions() => new(_ai, _ai, _clock, _ai, new TenantOperationsActions(_ai));

    [Fact, UnitCase("FN-017-04", "UTCID05", "N", Pre = "Valid stored state", Input = "First bounded synchronization page",
        Return = "One tenant, all three leased capabilities", Exception = "None")]
    public async Task FN017_04_UTCID05_SendsEveryCapabilityWithIncreasingRevision()
    {
        var result = await new SynchronizeAiEntitlementsCommandHandler(Actions()).Handle(new(null, 100, 1), default);

        Assert.Equal((1, 0), (result.Sent, result.Failed));
        Assert.Equal(AiEntitlementRules.FeatureCodes, _ai.Sent.Select(s => s.CapabilityCode));
        Assert.Equal(new long[] { 1, 2, 3 }, _ai.Sent.Select(s => s.SourceRevision));
        Assert.All(_ai.Sent, s => Assert.Equal(_clock.Now.AddSeconds(60), s.EffectiveUntil));
    }

    [Fact, UnitCase("FN-017-04", "UTCID06", "A", Pre = "AI transport rejects the first tenant", Input = "Two tenants in one page",
        Return = "Failure counted; second tenant fully synchronized", Exception = "None")]
    public async Task FN017_04_UTCID06_OneFailedTenantDoesNotStarveTheNext()
    {
        var next = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        var state = new FakeTenantStore
        {
            Row = TestData.Tenant(id: next)
        };
        TestData.Term(state.Row);
        _ai.Tenants[next] = state;
        _ai.FailedTenants.Add(TestData.TenantId);

        var result = await new SynchronizeAiEntitlementsCommandHandler(Actions()).Handle(new(null, 100, 1), default);

        Assert.Equal((1, 1), (result.Sent, result.Failed));
        Assert.Equal(3, _ai.Sent.Count);
        Assert.All(_ai.Sent, s => Assert.Equal(next, s.TenantId));
    }
}
