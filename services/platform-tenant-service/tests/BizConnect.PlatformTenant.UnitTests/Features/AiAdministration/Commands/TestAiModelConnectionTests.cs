using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands;

// FN-017-03 Manage AI providers, models, usage policy and statistics
public sealed class TestAiModelConnectionTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Test() =>
        new TestAiModelConnectionCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("chat", new("local"), "corr"), default);

    [Fact, UnitCase("FN-017-03", "UTCID08", "N", Pre = "Authenticated Super Admin; existing tenant when requested", Input = "TestAiModelConnection request",
        Return = "AI result returned; correct operation sent once", Exception = "None")]
    public async Task FN017_03_UTCID08_ForwardsAuthorizedRequest()
    {
        var result = await Test();

        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);

        Assert.Equal((AiAdminOperation.TestModel, "chat", "corr"), (call.Operation, call.Code, call.Correlation));
    }
}
