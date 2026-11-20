using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.UpdateAiModel;

public sealed class UpdateAiModelCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var req = new AiModelRequest("openai", "GPT-4", "gpt-4", "CHAT", 8192, 4096, true); var res = await new UpdateAiModelCommandHandler(Actions()).Handle(new("gpt-4", req, "corr"), default); Assert.Same(_ai.Result, res); Assert.Equal(AiAdminOperation.PutModel, _ai.Calls[0].Operation);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => new UpdateAiModelCommandHandler(Actions()).Handle(new("gpt-4", new("openai", "GPT-4", "gpt-4", "CHAT", 8192, 4096, true), "corr"), default));
    }
}
