using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.TestAiModelConnection;

public sealed class TestAiModelConnectionCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Test() =>
        new TestAiModelConnectionCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("chat", new("local"), "corr"), default);

    [Fact]
    public async Task ForwardsTestModelRequest()
    {
        var result = await Test();
        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);
        Assert.Equal((AiAdminOperation.TestModel, "chat", "corr"), (call.Operation, call.Code, call.Correlation));
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => Test());
    }
}
