using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration;

// FN-062-01 View and update AI usage policy
public sealed class AiAdministrationActionsTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact, UnitCase("FN-062-01", "UTCID02", "A", Pre = "SA edits the AI usage policy", Input = "Usage policy without configuration",
        Return = "No update sent", Exception = "ApplicationValidationException")]
    public async Task FN062_01_UTCID02_RejectsMissingUsagePolicyConfiguration()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null, new AiUsagePolicyRequest(null!), "corr", default));
        Assert.Empty(_ai.Calls);
    }

}
