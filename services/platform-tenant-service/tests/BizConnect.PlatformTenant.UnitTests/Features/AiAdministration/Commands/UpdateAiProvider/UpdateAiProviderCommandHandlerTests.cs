using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.UpdateAiProvider;

public sealed class UpdateAiProviderCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var req = new AiProviderRequest("OpenAI", "https://api.openai.com", true); var res = await new UpdateAiProviderCommandHandler(Actions()).Handle(new("openai", req, "corr"), default); Assert.Same(_ai.Result, res); Assert.Equal(AiAdminOperation.PutProvider, _ai.Calls[0].Operation);
    }
}
