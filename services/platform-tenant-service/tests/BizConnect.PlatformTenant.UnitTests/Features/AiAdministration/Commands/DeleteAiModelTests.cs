using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands;

// FN-017-03 Manage AI providers, models, usage policy and statistics
public sealed class DeleteAiModelTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Delete() =>
        new DeleteAiModelCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("chat", new("local"), "corr"), default);

    [Fact, UnitCase("FN-017-03", "UTCID05", "N", Pre = "Authenticated Super Admin; existing tenant when requested", Input = "DeleteAiModel request",
        Return = "AI result returned; correct operation sent once", Exception = "None")]
    public async Task FN017_03_UTCID05_ForwardsAuthorizedRequest()
    {
        var result = await Delete();

        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);

        Assert.Equal((AiAdminOperation.DeleteModel, "chat", "corr"), (call.Operation, call.Code, call.Correlation));
    }
}
