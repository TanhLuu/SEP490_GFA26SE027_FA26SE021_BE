using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;

namespace BizConnect.CompanyMembership.UnitTests.Domain;

// FN-019-02 Submit, resubmit and track progress
public sealed class BusinessRegistrationRulesTests
{
    [Fact, UnitCase("FN-019-02", "UTCID01", "N", Pre = "Draft and under-review dossiers", Input = "Approval transition",
        Return = "Only reviewed dossier can approve", Exception = "None")]
    public void FN019_02_UTCID01_ApprovalRequiresAnAdministrativeReview()
    {
        Assert.False(BusinessRegistrationRules.Transition(BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.APPROVED));
        Assert.True(BusinessRegistrationRules.Transition(BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.APPROVED));
    }
}
