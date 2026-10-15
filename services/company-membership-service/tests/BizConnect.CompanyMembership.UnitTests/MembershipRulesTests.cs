using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipRulesTests
{
    // Joining has no second business dossier review round.
    public void JoinTransitionsOnlyAllowSubmissionAcceptanceRejection()
    {
        var allowed = new HashSet<(MembershipApplicationStatus, MembershipApplicationStatus)>
        {
            (MembershipApplicationStatus.DRAFT, MembershipApplicationStatus.SUBMITTED),
            (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.REJECTED),
            (MembershipApplicationStatus.SUBMITTED, MembershipApplicationStatus.APPROVED)
        };
        foreach (var from in Enum.GetValues<MembershipApplicationStatus>())
        {
            Assert.Equal(from is MembershipApplicationStatus.DRAFT, MembershipRules.Editable(from));
            foreach (var to in Enum.GetValues<MembershipApplicationStatus>())
                Assert.Equal(allowed.Contains((from, to)), MembershipRules.Transition(from, to));
        }
    }
    public void PackageSelectionRequiresActiveSameTenantAndJoiningCannotAssignAuthority()
    {
        var tenant = Guid.NewGuid();
        var package = new MembershipPackage { TenantId = tenant, Status = ActiveStatus.ACTIVE };
        Assert.True(MembershipRules.PackageSelectable(tenant, package));
        Assert.False(MembershipRules.PackageSelectable(Guid.NewGuid(), package));
        package.Status = ActiveStatus.INACTIVE;
        Assert.False(MembershipRules.PackageSelectable(tenant, package));
        foreach (var forbidden in new[] { "Status", "ReviewedByAccountId", "ApprovedPackageId", "SubmittedByAccountId", "CompanyId" })
            Assert.DoesNotContain(forbidden, typeof(ApplicationCreateInput).GetProperties().Select(x => x.Name));
    }
}