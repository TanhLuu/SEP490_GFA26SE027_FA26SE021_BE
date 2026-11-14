using BizConnect.CompanyMembership.Application.Behaviors;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Behaviors;

// FN-060-01 Look up activity logs (administrative changes recorded for the log)
/// <summary>Industries go to the platform audit log; membership packages to their association's.</summary>
public sealed class AdminActivityRulesTests
{
    [Fact, UnitCase("FN-060-01", "UTCID05", "N", Pre = "Super Admin deletes an industry; Association Admin deactivates a membership package", Input = "IndustryDeleteCommand, SetPackageActiveCommand(active false)",
        Return = "Industry_DELETED without association (platform log); MembershipPackage_DEACTIVATED with its association")]
    public void FN060_01_UTCID05_IndustryIsPlatformWidePackageKeepsAssociation()
    {
        var id = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        Assert.Equal(new AdminActivityEntry("Industry_DELETED", "Industry", id, null), AdminActivityRules.Describe(new IndustryDeleteCommand(id), null));
        Assert.Equal(new AdminActivityEntry("MembershipPackage_DEACTIVATED", "MembershipPackage", id, tenant),
            AdminActivityRules.Describe(new SetPackageActiveCommand(tenant, id, false), null));
    }
}
