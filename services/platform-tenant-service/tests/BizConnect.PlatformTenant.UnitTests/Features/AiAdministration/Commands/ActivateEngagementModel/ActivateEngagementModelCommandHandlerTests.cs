using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ActivateEngagementModel;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.ActivateEngagementModel;

public sealed class ActivateEngagementModelCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var id = Guid.NewGuid(); var res = await new ActivateEngagementModelCommandHandler(Actions()).Handle(new(id, "corr"), default); Assert.Same(_ai.Result, res); Assert.Equal((AiAdminOperation.ActivateEngagementModel, id.ToString("D"), "corr"), (_ai.Calls[0].Operation, _ai.Calls[0].Code, _ai.Calls[0].Correlation));
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => new ActivateEngagementModelCommandHandler(Actions()).Handle(new(Guid.NewGuid(), "corr"), default));
    }
}
