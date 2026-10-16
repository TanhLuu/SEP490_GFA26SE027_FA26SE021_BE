using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class Phase5RulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void ActionContracts_RequireVersionAndReason()
    {
        static bool Valid(object input) => System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input,
            new System.ComponentModel.DataAnnotations.ValidationContext(input), new List<System.ComponentModel.DataAnnotations.ValidationResult>(), true);
        Assert.False(Valid(new MembershipActionInput { Version = 0, Reason = "" }));
        Assert.False(Valid(new MembershipActionInput { Reason = "Request" }));
        Assert.True(Valid(new MembershipActionInput { Version = 0, Reason = "Request" }));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void LifecycleMatrix_OnlyDirectActions()
    {
        foreach (var from in Enum.GetValues<MembershipStatus>())
        foreach (var to in Enum.GetValues<MembershipStatus>())
            Assert.Equal(to == MembershipStatus.SUSPENDED && from == MembershipStatus.ACTIVE || to == MembershipStatus.CANCELLED && from != MembershipStatus.CANCELLED,
                MembershipManagementRules.Transition(from, to));
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Reason(" "));
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Reason(new string('x', 2001)));
    }
}
