using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiUsagePolicy;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.UpdateAiUsagePolicy;

public sealed class UpdateAiUsagePolicyCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var config = new AiUsageConfiguration("DEFAULT", 1000, true, 60, 3, 60, 10); var req = new AiUsagePolicyRequest(config); var res = await new UpdateAiUsagePolicyCommandHandler(Actions()).Handle(new(req, "corr"), default); Assert.Same(_ai.Result, res); Assert.Equal(AiAdminOperation.PutUsagePolicy, _ai.Calls[0].Operation);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => new UpdateAiUsagePolicyCommandHandler(Actions()).Handle(new(new(new("DEFAULT", 1000, true, 60, 3, 60, 10)), "corr"), default));
    }
}
