using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;

namespace BizConnect.PlatformTenant.UnitTests.Domain;

// FN-014-05 Request reverification of the legal dossier
public sealed class AssociationVerificationRulesTests
{

    [Fact, UnitCase("FN-014-05", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public void FN014_05_UTCID01_DeadlineOnlyAppliesToEditableDossier()
    {
        var row = new LegalCase
        {
            Status = AssociationVerificationStatus.DRAFT,
            DueAt = TestData.Now
        };

        Assert.True(row.IsOverdue(TestData.Now));
        row.Status = AssociationVerificationStatus.SUBMITTED;

        Assert.False(row.IsOverdue(TestData.Now));
    }

    [Fact, UnitCase("FN-014-05", "UTCID02", "N", Pre = "Suspension was imposed manually", Input = "Legal approval restoration attempt",
        Return = "Tenant remains suspended", Exception = "None")]
    public void FN014_05_UTCID02_ManualSuspensionIsNotAutomaticallyRestored()
    {
        var tenant = TestData.Tenant(TenantStatus.SUSPENDED);
        var row = new LegalCase
        {
            TenantId = tenant.TenantId,
            SuspendedByCase = false
        };

        Assert.False(row.RestoreOwnedSuspension(tenant, TestData.AccountId, "Approved dossier", TestData.Now));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }
}
