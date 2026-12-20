using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiRuntime;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Commands.UpdateAiRuntime;

/// <summary>
/// Only a super administrator may change the shared model pair. Preserve the configuration version and
/// embedding confirmation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateAiRuntimeCommandHandlerTests
{
    private static AiRuntimeSelectionRequest Selection(bool confirmed) => new(
        new("ollama", "chat"), new("ollama", "embedding"), new string('a', 64), confirmed);

    [Trait("Type", "N")]
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreservesModelReferencesVersionAndEmbeddingConfirmation(bool confirmed)
    {
        var client = new FakeAiAdministration();
        var actions = new AiAdministrationActions(new TestAccount(), new FakeTenantReadStore(), client);
        var selection = Selection(confirmed);
        await new UpdateAiRuntimeCommandHandler(actions).Handle(new(selection, "runtime-change"), default);
        var call = Assert.Single(client.Calls);
        Assert.Equal(AiAdminOperation.PutRuntime, call.Operation);
        Assert.Same(selection, call.Body);
        Assert.Equal("runtime-change", call.Correlation);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonSuperAdminCannotChangeTheSharedModelPair()
    {
        var client = new FakeAiAdministration();
        var actions = new AiAdministrationActions(new TestAccount { IsSuperAdmin = false }, new FakeTenantReadStore(), client);
        await Assert.ThrowsAsync<ForbiddenException>(() => new UpdateAiRuntimeCommandHandler(actions)
            .Handle(new(Selection(true), "denied"), default));
        Assert.Empty(client.Calls);
    }
}
