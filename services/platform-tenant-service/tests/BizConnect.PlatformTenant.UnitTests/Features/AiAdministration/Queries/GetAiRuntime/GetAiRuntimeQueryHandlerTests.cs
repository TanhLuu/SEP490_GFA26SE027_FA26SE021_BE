using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiRuntime;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Queries.GetAiRuntime;

public sealed class GetAiRuntimeQueryHandlerTests
{
    [Fact]
    public async Task SuperAdminReadsTheCurrentPairAndConfigurationVersion()
    {
        var expected = new AiRuntimeStatus(true, "ADMIN_CONFIGURATION", "AI_RUNTIME_CONFIGURED",
            new("ollama", "chat", "Chat"), new("ollama", "embedding", "Embedding"), new string('a', 64));
        var client = new FakeAiAdministration { Result = expected };
        var actions = new AiAdministrationActions(new TestAccount(), new FakeTenantReadStore(), client);
        var result = await new GetAiRuntimeQueryHandler(actions).Handle(new("runtime-read"), default);
        Assert.Same(expected, result);
        Assert.Equal(AiAdminOperation.Runtime, Assert.Single(client.Calls).Operation);
    }

    [Fact]
    public async Task NonSuperAdminCannotReadModelAdministration()
    {
        var client = new FakeAiAdministration();
        var actions = new AiAdministrationActions(new TestAccount { IsSuperAdmin = false }, new FakeTenantReadStore(), client);
        await Assert.ThrowsAsync<ForbiddenException>(() => new GetAiRuntimeQueryHandler(actions).Handle(new("denied"), default));
        Assert.Empty(client.Calls);
    }

    [Fact]
    public async Task AiServiceFailureIsReturnedInsteadOfInventingAConfiguredPair()
    {
        var failure = new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE");
        var client = new FakeAiAdministration { Failure = failure };
        var actions = new AiAdministrationActions(new TestAccount(), new FakeTenantReadStore(), client);
        var error = await Assert.ThrowsAsync<AiAdministrationFailure>(() => new GetAiRuntimeQueryHandler(actions).Handle(new("offline"), default));
        Assert.Same(failure, error);
        Assert.Single(client.Calls);
    }
}
