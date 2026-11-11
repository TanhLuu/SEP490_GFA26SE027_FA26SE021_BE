using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiEntitlements.Commands;

// FN-017-01 View features, quotas and usage
public sealed class SynchronizeAiEntitlementsTests
{
    private readonly FakeAiEntitlements _ai = new();
    private readonly TestClock _clock = new();
    private AiEntitlementsActions Actions() => new(_ai, _ai, _clock, _ai, new TenantOperationsActions(_ai));

    [Fact, UnitCase("FN-017-01", "UTCID06", "N", Pre = "One active association with three AI capabilities", Input = "First bounded synchronization page",
        Return = "One tenant, all three leased capabilities", Exception = "None")]
    public async Task FN017_01_UTCID06_SendsEveryCapabilityWithIncreasingRevision()
    {
        var result = await new SynchronizeAiEntitlementsCommandHandler(Actions()).Handle(new(null, 100, 1), default);

        Assert.Equal((1, 0), (result.Sent, result.Failed));
        Assert.Equal(AiEntitlementRules.FeatureCodes, _ai.Sent.Select(s => s.CapabilityCode));
        Assert.Equal(new long[] { 1, 2, 3 }, _ai.Sent.Select(s => s.SourceRevision));
        Assert.All(_ai.Sent, s => Assert.Equal(_clock.Now.AddSeconds(60), s.EffectiveUntil));
    }
}
