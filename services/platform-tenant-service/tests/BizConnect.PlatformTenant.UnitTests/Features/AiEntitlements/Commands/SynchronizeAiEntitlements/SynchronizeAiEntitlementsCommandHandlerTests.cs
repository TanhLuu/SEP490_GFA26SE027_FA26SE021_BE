using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiEntitlements.Commands.SynchronizeAiEntitlements;

/// <summary>
/// Send purchased capabilities with increasing revisions so older messages cannot replace newer
/// entitlements.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SynchronizeAiEntitlementsCommandHandlerTests
{
    private readonly FakeAiEntitlements _ai = new();
    private readonly TestClock _clock = new();
    private AiEntitlementsActions Actions() => new(_ai, _ai, _clock, _ai, new TenantOperationsActions(_ai));

    [Fact]
    public async Task SendsEveryCapabilityWithIncreasingRevision()
    {
        var result = await new SynchronizeAiEntitlementsCommandHandler(Actions()).Handle(new(null, 100, 1), default);

        Assert.Equal((1, 0), (result.Sent, result.Failed));
        Assert.Equal(AiEntitlementRules.FeatureCodes, _ai.Sent.Select(s => s.CapabilityCode));
        Assert.Equal(new long[] { 1, 2, 3 }, _ai.Sent.Select(s => s.SourceRevision));
        Assert.All(_ai.Sent, s => Assert.Equal(_clock.Now.AddSeconds(60), s.EffectiveUntil));
    }

    [Fact]
    public async Task SingleItemBatchBoundarySynchronizes()
    {
        var result = await new SynchronizeAiEntitlementsCommandHandler(Actions()).Handle(new(TestData.TenantId, 1, 1), default);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task NullActionsThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new SynchronizeAiEntitlementsCommandHandler(null!).Handle(new(null, 100, 1), default));
    }
}
