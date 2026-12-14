using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.SharedAiConfiguration;
public sealed class SharedAiConfigurationTests
{
    [Theory]
    [InlineData(AiAdminOperation.PutProvider)]
    [InlineData(AiAdminOperation.PutModel)]
    [InlineData(AiAdminOperation.DeleteProvider)]
    [InlineData(AiAdminOperation.DeleteModel)]
    [InlineData(AiAdminOperation.PutRuntime)]
    public async Task SuperAdminCanManageSharedConfiguration(AiAdminOperation operation)
    {
        var client = new FakeAiAdministration();
        var actions = new AiAdministrationActions(new TestAccount(), new FakeTenantReadStore(), client);
        var result = await actions.ExecuteAsync(operation, null, null, null, "test", default);
        Assert.Same(client.Result, result);
        Assert.Equal(operation, Assert.Single(client.Calls).Operation);
    }

    [Theory]
    [InlineData(AiAdminOperation.PutProvider)]
    [InlineData(AiAdminOperation.PutModel)]
    [InlineData(AiAdminOperation.DeleteProvider)]
    [InlineData(AiAdminOperation.DeleteModel)]
    [InlineData(AiAdminOperation.PutRuntime)]
    [InlineData(AiAdminOperation.Runtime)]
    public async Task ConfigurationStillRequiresSuperAdmin(AiAdminOperation operation)
    {
        var client = new FakeAiAdministration();
        var actions = new AiAdministrationActions(new TestAccount { IsSuperAdmin = false }, new FakeTenantReadStore(), client);
        await Assert.ThrowsAsync<ForbiddenException>(() => actions.ExecuteAsync(operation, null, null, null, "test", default));
        Assert.Empty(client.Calls);
    }
}
