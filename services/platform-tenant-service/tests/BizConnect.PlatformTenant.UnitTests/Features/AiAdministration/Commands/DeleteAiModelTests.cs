using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands;

// FN-061-02 Manage models and assign AI capabilities; FN-061-01 Manage providers and connection configuration
public sealed class DeleteAiModelTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Delete() =>
        new DeleteAiModelCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("chat", new("local"), "corr"), default);

    [Fact, UnitCase("FN-061-02", "UTCID02", "N", Pre = "Authenticated Super Admin; existing tenant when requested", Input = "DeleteAiModel request",
        Return = "AI result returned; correct operation sent once", Exception = "None")]
    public async Task FN061_02_UTCID02_ForwardsAuthorizedRequest()
    {
        var result = await Delete();

        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);

        Assert.Equal((AiAdminOperation.DeleteModel, "chat", "corr"), (call.Operation, call.Code, call.Correlation));
    }

    [Fact, UnitCase("FN-061-01", "UTCID02", "N", Pre = "Authenticated Super Admin; provider 'local' not used by any association", Input = "Delete provider 'local'",
        Return = "AI result returned; DeleteProvider sent once for 'local'", Exception = "None")]
    public async Task FN061_01_UTCID02_DeletesUnusedProvider()
    {
        var result = await new DeleteAiProviderCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("local", "corr"), default);

        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);
        Assert.Equal((AiAdminOperation.DeleteProvider, "local", "corr"), (call.Operation, call.Code, call.Correlation));
    }
}
