using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class BusinessRulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void RegistrationLifecycle_AllowsRejectedCorrections_ButApprovalIsFinal()
    {
        var allowed = new HashSet<(BusinessRegistrationStatus, BusinessRegistrationStatus)>
        {
            (BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED),
            (BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW),
            (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO),
            (BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED),
            (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.APPROVED),
            (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.REJECTED),
            (BusinessRegistrationStatus.REJECTED, BusinessRegistrationStatus.SUBMITTED)
        };
        foreach (var from in Enum.GetValues<BusinessRegistrationStatus>())
        foreach (var to in Enum.GetValues<BusinessRegistrationStatus>())
            Assert.Equal(allowed.Contains((from, to)), Rules.Transition(from, to));
        Assert.True(Rules.Editable(BusinessRegistrationStatus.DRAFT));
        Assert.True(Rules.Editable(BusinessRegistrationStatus.NEED_MORE_INFO));
        Assert.True(Rules.Editable(BusinessRegistrationStatus.REJECTED));
        Assert.False(Rules.Editable(BusinessRegistrationStatus.UNDER_REVIEW));
        Assert.False(Rules.Editable(BusinessRegistrationStatus.APPROVED));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void Visibility_RequiresActiveAndExplicitPublic_AndDefaultsArePrivate()
    {
        foreach (var status in Enum.GetValues<CompanyStatus>())
        foreach (var level in Enum.GetValues<VisibilityLevel>())
            Assert.Equal(status == CompanyStatus.ACTIVE && level == VisibilityLevel.PUBLIC, Rules.Public(status, level));
        Assert.False(Rules.Public(CompanyStatus.ACTIVE, null));
        Assert.Equal(VisibilityLevel.PRIVATE, Rules.DefaultVisibility(null, null));
        Assert.Equal(VisibilityLevel.PUBLIC, Rules.DefaultVisibility(null, VisibilityLevel.PUBLIC));
        Assert.Equal(VisibilityLevel.PRIVATE, Rules.DefaultVisibility(VisibilityLevel.PRIVATE, VisibilityLevel.PUBLIC));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void VersionsAndOwnerDto_ProtectLegalAndSystemFields()
    {
        Rules.Version(3, 3);
        Assert.Equal(400, Assert.Throws<BusinessException>(() => Rules.Version(3, null)).Status);
        Assert.Equal(409, Assert.Throws<BusinessException>(() => Rules.Version(3, 2)).Status);
        var ownerFields = typeof(ProfileInput).GetProperties().Select(x => x.Name).ToArray();
        foreach (var field in new[] { "TaxId", "LegalName", "Status", "VerifiedAt", "CreatedAt", "UpdatedAt", "CompanyId" })
            Assert.DoesNotContain(field, ownerFields);
    }
}
