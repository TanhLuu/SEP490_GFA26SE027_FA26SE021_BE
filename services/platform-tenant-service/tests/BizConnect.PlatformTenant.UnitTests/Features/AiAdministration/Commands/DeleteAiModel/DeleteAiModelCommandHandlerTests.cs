using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.DeleteAiModel;

public sealed class DeleteAiModelCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Delete() =>
        new DeleteAiModelCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai)).Handle(new("chat", new("local"), "corr"), default);

    [Fact]
    public async Task ForwardsAuthorizedRequest()
    {
        var result = await Delete();

        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);

        Assert.Equal((AiAdminOperation.DeleteModel, "chat", "corr"), (call.Operation, call.Code, call.Correlation));
    }
}
