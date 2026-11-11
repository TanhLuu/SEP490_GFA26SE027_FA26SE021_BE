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

}
