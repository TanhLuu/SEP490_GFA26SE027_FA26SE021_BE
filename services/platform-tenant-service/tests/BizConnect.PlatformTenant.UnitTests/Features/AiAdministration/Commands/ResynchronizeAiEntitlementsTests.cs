using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ResynchronizeAiEntitlements;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands;

// FN-017-03 Manage AI providers, models, usage policy and statistics
public sealed class ResynchronizeAiEntitlementsTests
{
    private readonly FakeAiEntitlements _ai = new();
    private readonly TestClock _clock = new();
    private AiEntitlementsActions Actions() => new(_ai, _ai, _clock, _ai, new TenantOperationsActions(_ai));
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();

    private Task<AiEntitlementResyncResponse> Synchronize() =>
        new ResynchronizeAiEntitlementsCommandHandler(_actor, _tenants, _ai, Actions()).Handle(new(TestData.TenantId), default);

    [Fact, UnitCase("FN-017-03", "UTCID07", "N", Pre = "Valid stored state", Input = "Existing tenant id",
        Return = "Three capability snapshots sent", Exception = "None")]
    public async Task FN017_03_UTCID07_PushesAllCapabilitiesForRequestedTenant()
    {
        var result = await Synchronize();

        Assert.Equal(1, result.Sent);
        Assert.Equal(AiEntitlementRules.FeatureCodes, _ai.Sent.Select(s => s.CapabilityCode));
    }
}
