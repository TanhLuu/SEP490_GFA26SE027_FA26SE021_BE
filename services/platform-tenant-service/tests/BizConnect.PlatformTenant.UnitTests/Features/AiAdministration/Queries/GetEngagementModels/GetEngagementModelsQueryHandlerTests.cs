using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModels;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Queries.GetEngagementModels;

public sealed class GetEngagementModelsQueryHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var res = await new GetEngagementModelsQueryHandler(Actions()).Handle(new("corr"), default); Assert.Same(_ai.Result, res); Assert.Equal(AiAdminOperation.EngagementModels, _ai.Calls[0].Operation);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => new GetEngagementModelsQueryHandler(Actions()).Handle(new("corr"), default));
    }
}
