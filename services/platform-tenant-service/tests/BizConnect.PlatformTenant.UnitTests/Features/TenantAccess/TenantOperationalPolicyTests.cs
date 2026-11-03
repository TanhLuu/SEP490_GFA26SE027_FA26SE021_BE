using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAccess;

// FN-017-02 Configure association features
public sealed class TenantOperationalPolicyTests
{
    private readonly FakeTenantStore _store = new();

    [Fact, UnitCase("FN-017-02", "UTCID03", "N", Pre = "ACTIVE tenant and current ACTIVE paid subscription", Input = "Operational gate",
        Return = "Access allowed without writes", Exception = "None")]
    public async Task FN017_02_UTCID03_AllowsActivePaidTerm()
    {
        await new TenantOperationalPolicy(_store).EnsureAsync(TestData.TenantId, TestData.Now, default);

        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-017-02", "UTCID04", "B", Pre = "Subscription ends exactly now", Input = "Operational gate",
        Return = "Operational access denied", Exception = "ForbiddenException")]
    public async Task FN017_02_UTCID04_ExpiredSubscriptionCannotOperate()
    {
        _store.Row!.Subscriptions[0].EndsAt = TestData.Now;

        await Assert.ThrowsAsync<ForbiddenException>(() => new TenantOperationalPolicy(_store).EnsureAsync(TestData.TenantId, TestData.Now, default));
    }
}
