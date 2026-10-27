using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Insights;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EngagementOpportunitiesTests
{
    private static readonly DateTimeOffset Now=new(2026,10,15,0,0,0,TimeSpan.Zero);
    private static readonly Guid Package=Guid.NewGuid();
    private static EngagementMembershipPeriod Period(int start,int end,Guid? package=null)=>new(Now.AddDays(start),Now.AddDays(end),package??Package);
    private static Event Event(int start,int end)=>BizConnect.CommunityEvent.Domain.Events.Event.Create(Guid.NewGuid(),Guid.NewGuid(),new("Event",Now.AddDays(start),Now.AddDays(end)),Now.AddDays(-30));
    private static Survey Survey(int start,int end,Guid package)=>BizConnect.CommunityEvent.Domain.Surveys.Survey.Create(Guid.NewGuid(),Guid.NewGuid(),"Survey",null,false,Now.AddDays(start),Now.AddDays(end),[new(SurveyAudienceType.MEMBERSHIP_PACKAGE,package)],[],Now.AddDays(-30));

    [Fact]
    public void New_member_is_not_penalized_for_events_before_joining_or_in_unpaid_gaps()
    {
        var eligible=EngagementOpportunities.Events([Period(-30,-20),Period(-2,0)]).Compile();
        Assert.False(eligible(Event(-15,-14)));Assert.False(eligible(Event(-4,-3)));
        Assert.True(eligible(Event(-2,-1)));Assert.True(eligible(Event(-25,-24)));
        Assert.False(EngagementOpportunities.Events([]).Compile()(Event(-2,-1)));
    }

    [Fact]
    public void Survey_audience_package_must_match_during_the_actual_access_period()
    {
        var previous=Guid.NewGuid();var company=Guid.NewGuid();
        var eligible=EngagementOpportunities.Surveys([Period(-30,-20,previous),Period(-2,0)]).Compile();
        Assert.False(eligible(Survey(-10,-5,previous)));
        Assert.False(eligible(Survey(-10,-5,Package)));
        Assert.True(eligible(Survey(-2,-1,Package)));
        Assert.True(eligible(Survey(-25,-24,previous)));
    }

    [Fact]
    public void Voting_closed_before_joining_is_not_an_available_opportunity()
    {
        var session=VotingSession.Create(Guid.NewGuid(),Guid.NewGuid(),new("Vote",null,Now.AddDays(-10),Now.AddDays(1),VotingResultVisibility.INTERNAL_ONLY,"NONE",null,[new("A"),new("B")]),Now.AddDays(-11));
        session.Open([Guid.NewGuid()],Now.AddDays(-10));session.Close(Now.AddDays(-5));
        Assert.False(EngagementOpportunities.Votes([Period(-2,0)]).Compile()(session));
        Assert.True(EngagementOpportunities.Votes([Period(-9,-6)]).Compile()(session));
    }

    [Fact]
    public void Bounded_interval_predicates_translate_to_owner_SQL_without_opening_database()
    {
        using var db=new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unused;Username=unused;Password=unused").Options);
        var periods=Enumerable.Range(0,64).Select(_=>Period(-2,0)).ToArray();
        Assert.Contains("starts_at",db.Events.Where(EngagementOpportunities.Events(periods)).ToQueryString());
        var surveys=db.Surveys.Where(EngagementOpportunities.Surveys(periods)).ToQueryString();
        Assert.Contains("survey_audiences",surveys);Assert.DoesNotContain("survey_answers",surveys);
        var votes=db.VotingSessions.Where(EngagementOpportunities.Votes(periods)).ToQueryString();
        Assert.Contains("closed_at",votes);Assert.DoesNotContain("ballots",votes);
    }
}
