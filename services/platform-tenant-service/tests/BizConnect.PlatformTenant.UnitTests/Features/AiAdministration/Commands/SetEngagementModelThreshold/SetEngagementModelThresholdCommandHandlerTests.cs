using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.SetEngagementModelThreshold;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.SetEngagementModelThreshold;

public sealed class SetEngagementModelThresholdCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var id = Guid.NewGuid(); var res = await new SetEngagementModelThresholdCommandHandler(Actions()).Handle(new(id, new(0.5), "corr"), default); Assert.Same(_ai.Result, res); Assert.Equal(AiAdminOperation.SetEngagementModelThreshold, _ai.Calls[0].Operation);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => new SetEngagementModelThresholdCommandHandler(Actions()).Handle(new(Guid.NewGuid(), new(0.5), "corr"), default));
    }
}
