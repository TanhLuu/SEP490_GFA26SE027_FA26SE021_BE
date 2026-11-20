using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.DeleteAiProvider;

public sealed class DeleteAiProviderCommandHandlerTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private Task<object> Delete() =>
        new DeleteAiProviderCommandHandler(new AiAdministrationActions(_actor, _tenants, _ai, _ai, _ai)).Handle(new("local", "corr"), default);

    [Fact]
    public async Task DeletesUnusedProvider()
    {
        var result = await Delete();
        Assert.Same(_ai.Result, result);
        var call = Assert.Single(_ai.Calls);
        Assert.Equal((AiAdminOperation.DeleteProvider, "local", "corr"), (call.Operation, call.Code, call.Correlation));
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;
        await Assert.ThrowsAsync<ForbiddenException>(() => Delete());
    }
}
