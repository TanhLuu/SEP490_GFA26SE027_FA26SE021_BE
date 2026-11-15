using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Domain;

// FN-013-02 Suspend, restore or reactivate
// FN-013-02 Suspend, restore or reactivate; FN-013-03 Start closing and close an association
public sealed class TenantRulesTests
{

    [Fact, UnitCase("FN-013-02", "UTCID01", "N", Pre = "Association ACTIVE", Input = "Suspend ACTIVE tenant with reason",
        Return = "State, version and history changed once", Exception = "None")]
    public void FN013_02_UTCID01_SuspensionAddsOneReasonedHistoryEntry()
    {
        var tenant = TestData.Tenant();
        var version = tenant.Version;
        tenant.Suspend(TestData.AccountId, "Review", TestData.Now);

        Assert.Equal((TenantStatus.SUSPENDED, version + 1, "Review"), (tenant.Status, tenant.Version, tenant.StatusHistory.Last().Reason));
    }

    [Fact, UnitCase("FN-013-03", "UTCID03", "A", Pre = "Association still PROVISIONING", Input = "Close the tenant",
        Return = "State unchanged", Exception = "DomainValidationException")]
    public void FN013_03_UTCID03_TenantNotYetOperatingCannotBeClosed()
    {
        var tenant = TestData.Tenant(TenantStatus.PROVISIONING);

        Assert.Throws<DomainValidationException>(() => tenant.Close(TestData.AccountId, TestData.Now));
        Assert.Equal(TenantStatus.PROVISIONING, tenant.Status);
    }
}
