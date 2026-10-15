using BizConnect.CompanyMembership.Application.Insights;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class EngagementMembershipFactsTests
{
    private static readonly DateTimeOffset Now = new(2026,10,15,0,0,0,TimeSpan.Zero);
    private static MembershipPackageSubscription Term(int starts,int ends,string status="PAID") =>
        new(){Status=status,StartsAt=Now.AddDays(starts),EndsAt=Now.AddDays(ends)};

    [Fact]
    public void Expired_paid_members_are_still_candidates_but_departed_and_pending_members_are_not()
    {
        var eligible=EngagementMembershipFacts.AssessmentCandidate.Compile();
        foreach(var status in Enum.GetValues<MembershipStatus>())
            Assert.Equal(status is MembershipStatus.ACTIVE or MembershipStatus.EXPIRED,eligible(new(){Status=status}));
    }

    [Theory]
    [InlineData(-60,-1,true)]
    [InlineData(-60,-30,false)]
    [InlineData(0,30,false)]
    [InlineData(-1,1,true)]
    public void Historical_paid_access_is_preserved_only_when_term_overlaps_window(int starts,int ends,bool expected)
    {
        Assert.Equal(expected,EngagementMembershipFacts.Overlaps(Term(starts,ends),Now.AddDays(-30),Now));
        Assert.False(EngagementMembershipFacts.Overlaps(Term(starts,ends,"PENDING"),Now.AddDays(-30),Now));
    }

    [Theory]
    [InlineData(-30,30,"EXPIRING")]
    [InlineData(-30,31,"ACTIVE")]
    [InlineData(-30,0,"EXPIRED")]
    public void Renewal_is_separate_and_uses_current_paid_term_end(int starts,int ends,string status)
    {
        var renewal=EngagementMembershipFacts.Renewal([Term(starts,ends)],Now,30);
        Assert.Equal(status,renewal.Status);Assert.Equal(Now.AddDays(ends),renewal.EndsAt);Assert.False(renewal.Renewed);
    }

    [Theory]
    [InlineData(10,"PAID",true)]
    [InlineData(11,"PAID",false)]
    [InlineData(10,"PENDING",false)]
    public void Renewal_requires_a_paid_contiguous_next_term(int nextStarts,string nextStatus,bool renewed)
    {
        var renewal=EngagementMembershipFacts.Renewal([Term(-20,10),Term(nextStarts,40,nextStatus)],Now,30);
        Assert.Equal(renewed,renewal.Renewed);Assert.Equal(renewed?"ACTIVE":"EXPIRING",renewal.Status);
        Assert.Equal(Now.AddDays(10),renewal.EndsAt);
    }

    [Fact]
    public void Pending_and_future_purchases_do_not_claim_current_membership()
    {
        Assert.Equal("NONE",EngagementMembershipFacts.Renewal([Term(-20,10,"PENDING"),Term(1,31)],Now,30).Status);
        Assert.Equal("NONE",EngagementMembershipFacts.Renewal([],Now,30).Status);
    }

    [Fact]
    public void Purchased_benefits_preserve_default_and_zero_limit_semantics()
    {
        var definition=new MembershipBenefitDefinition{DefaultWhenUnset=BenefitDefaultWhenUnset.UNLIMITED};
        Assert.True(EngagementMembershipFacts.Includes(definition,null));
        Assert.False(EngagementMembershipFacts.Includes(definition,new(){Included=false}));
        Assert.False(EngagementMembershipFacts.Includes(definition,new(){Included=true,LimitValue=0}));
        Assert.True(EngagementMembershipFacts.Includes(definition,new(){Included=true,LimitValue=1}));
        definition.DefaultWhenUnset=BenefitDefaultWhenUnset.NOT_INCLUDED;
        Assert.False(EngagementMembershipFacts.Includes(definition,null));
        Assert.True(EngagementMembershipFacts.Includes(definition,new(){Included=true}));
    }
}
