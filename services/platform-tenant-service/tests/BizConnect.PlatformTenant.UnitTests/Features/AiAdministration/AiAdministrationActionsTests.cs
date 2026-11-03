using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration;

// FN-017-03 Manage AI providers, models, usage policy and statistics
public sealed class AiAdministrationActionsTests
{
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();
    private AiAdministrationActions Actions() => new(_actor, _tenants, _ai, _ai, _ai);

    [Fact, UnitCase("FN-017-03", "UTCID01", "B", Pre = "Valid stored state", Input = "Provider code contains slash",
        Return = "No outbound call", Exception = "ApplicationValidationException")]
    public async Task FN017_03_UTCID01_RejectsInvalidProviderCode()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.Providers, "bad/code", null, null, "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-017-03", "UTCID02", "A", Pre = "Tenant does not exist", Input = "Tenant usage",
        Return = "No outbound call", Exception = "NotFoundException")]
    public async Task FN017_03_UTCID02_RejectsUnknownTenant()
    {
        _tenants.Tenants.Clear();

        await Assert.ThrowsAsync<NotFoundException>(() => Actions().ExecuteAsync(AiAdminOperation.TenantUsage, null, TestData.TenantId, null, "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-017-03", "UTCID03", "A", Pre = "Valid stored state", Input = "Usage policy without request id",
        Return = "No update sent", Exception = "ApplicationValidationException")]
    public async Task FN017_03_UTCID03_RejectsMissingUsagePolicyIdentity()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Actions().ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null, new AiUsagePolicyRequest(Guid.Empty, 1, new("concise", 1000, false, 0, 0, 5, 1)), "corr", default));
        Assert.Empty(_ai.Calls);
    }

    [Fact, UnitCase("FN-017-03", "UTCID04", "A", Pre = "Authenticated account is not Super Admin", Input = "Execute Models operation",
        Return = "No outbound AI call", Exception = "ForbiddenException")]
    public async Task FN017_03_UTCID04_RejectsNonAdministrator()
    {
        _actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Actions().ExecuteAsync(AiAdminOperation.Models, null, null, null, "corr", default));
        Assert.Empty(_ai.Calls);
    }
}
