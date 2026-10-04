using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class Phase5RulesTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void RequestContracts_RequireVersionReasonContactNameAndBoundedTagName()
    {
        static bool Valid(object input) => System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input,
            new System.ComponentModel.DataAnnotations.ValidationContext(input), new List<System.ComponentModel.DataAnnotations.ValidationResult>(), true);
        Assert.False(Valid(new ChangeRequestInput { Version = 0, Reason = "Request" }));
        Assert.False(Valid(new ChangeRequestInput { RequestType = MembershipChangeRequestType.REACTIVATE, Reason = "Request" }));
        Assert.True(Valid(new ChangeRequestInput { Version = 0, RequestType = MembershipChangeRequestType.REACTIVATE, Reason = "Request" }));
        Assert.False(Valid(new MembershipContactInput { Version = 0, FullName = "Person", Email = "invalid" }));
        Assert.False(Valid(new MembershipContactInput { Version = 0 }));
        Assert.True(Valid(new MembershipContactInput { Version = 0, FullName = "Person", Email = "person@example.test" }));
        Assert.True(Valid(new MembershipTagInput { Name = new string('x', 100) }));
        Assert.False(Valid(new MembershipTagInput { Name = new string('x', 101) }));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void LifecycleMatrix_OnlyExplicitTransitionsAndReviewedReactivation()
    {
        foreach (var from in Enum.GetValues<MembershipStatus>())
        foreach (var to in Enum.GetValues<MembershipStatus>())
            Assert.Equal(from == MembershipStatus.ACTIVE && to is MembershipStatus.SUSPENDED or MembershipStatus.EXPIRED or MembershipStatus.CANCELLED,
                MembershipManagementRules.Transition(from, to));
        foreach (var state in Enum.GetValues<MembershipStatus>())
        {
            Assert.Equal(state is MembershipStatus.SUSPENDED or MembershipStatus.EXPIRED, MembershipManagementRules.Reactivate(state));
            if (state != MembershipStatus.ACTIVE) Assert.Equal("ACTIVE_MEMBERSHIP_REQUIRED", Assert.Throws<BusinessException>(() => MembershipManagementRules.Active(state)).Code);
        }
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Reason(" "));
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Reason(new string('x', 2001)));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void Hierarchy_RejectsSelfCycleAndMissingParent_AllowsFlexibleTrees()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        var parents = new Dictionary<Guid, Guid?> { [a] = null, [b] = a, [c] = b };
        MembershipManagementRules.Hierarchy(c, b, parents);
        Assert.Equal("UNIT_HIERARCHY_CYCLE", Assert.Throws<BusinessException>(() => MembershipManagementRules.Hierarchy(a, a, parents)).Code);
        Assert.Equal("UNIT_HIERARCHY_CYCLE", Assert.Throws<BusinessException>(() => MembershipManagementRules.Hierarchy(a, c, parents)).Code);
        Assert.Equal("PARENT_UNIT_NOT_FOUND", Assert.Throws<BusinessException>(() => MembershipManagementRules.Hierarchy(a, Guid.NewGuid(), parents)).Code);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public void OfferVisibility_RequiresActiveMembershipAndHalfOpenUtcPeriod()
    {
        var now = DateTimeOffset.UtcNow;
        var offer = new MemberOffer { Status = MemberOfferStatus.ACTIVE, ValidFrom = now, ValidTo = now.AddHours(1) };
        foreach (var state in Enum.GetValues<MembershipStatus>()) Assert.Equal(state == MembershipStatus.ACTIVE, MembershipManagementRules.Visible(state, offer, now));
        Assert.False(MembershipManagementRules.Visible(MembershipStatus.ACTIVE, offer, now.AddHours(1)));
        Assert.False(MembershipManagementRules.Visible(MembershipStatus.ACTIVE, offer, now.AddSeconds(-1)));
        foreach (var state in Enum.GetValues<MemberOfferStatus>()) { offer.Status = state; Assert.Equal(state == MemberOfferStatus.ACTIVE, MembershipManagementRules.Visible(MembershipStatus.ACTIVE, offer, now)); }
        MembershipManagementRules.Period(now, now.AddHours(1));
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Period(now, now));
        Assert.Throws<BusinessException>(() => MembershipManagementRules.Period(now.ToOffset(TimeSpan.FromHours(7)), null));
    }
}
