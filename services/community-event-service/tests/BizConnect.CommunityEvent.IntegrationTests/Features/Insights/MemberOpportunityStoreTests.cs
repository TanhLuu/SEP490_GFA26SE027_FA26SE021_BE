using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadMemberOpportunities;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Insights;

public sealed class MemberOpportunityStoreTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task OnlyWhatTheMemberCanStillTakePartInIsListed()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = DateTimeOffset.UtcNow;
        var (company, membership, package, otherPackage) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Event Event(string title, EventStatus status, int startsInDays)
        {
            var starts = now.AddDays(startsInDays);
            var e = new Event { EventId = Guid.NewGuid(), TenantId = tenant, Title = title, Visibility = ContentVisibility.MEMBERS_ONLY,
                Status = status, Capacity = 50, StartsAt = starts, EndsAt = starts.AddHours(2), PaymentRequired = false,
                CreatedByAccountId = Guid.NewGuid(), CreatedAt = now.AddDays(-10), UpdatedAt = now.AddDays(-10) };
            db.Events.Add(e);
            return e;
        }
        Event("Hội thảo sắp tới", EventStatus.OPEN, 7);
        Event("Bản nháp", EventStatus.DRAFT, 7);
        Event("Đã hủy", EventStatus.CANCELLED, 7);
        Event("Quá xa", EventStatus.OPEN, 90);
        Event("Đã diễn ra", EventStatus.COMPLETED, -3);
        var registered = Event("Đã đăng ký", EventStatus.OPEN, 5);
        db.EventRegistrations.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = registered.EventId, AccountId = Guid.NewGuid(),
            CompanyId = company, Status = EventRegistrationStatus.CONFIRMED, RegisteredAt = now.AddDays(-1), Version = 1 });

        Survey Survey(string title, SurveyAudienceInput audience)
        {
            var s = SurveyRules.Create(tenant, Guid.NewGuid(), title, null, false, now.AddDays(-1), now.AddDays(5), [audience],
                [new SurveyQuestionInput("Ý kiến của bạn?", SurveyQuestionType.TEXT, true)], now.AddDays(-2));
            s.Status = SurveyStatus.OPEN;
            db.Surveys.Add(s);
            return s;
        }
        Survey("Khảo sát chung", new(SurveyAudienceType.ALL_MEMBERS));
        Survey("Khảo sát gói của hội viên", new(SurveyAudienceType.MEMBERSHIP_PACKAGE, package));
        Survey("Khảo sát gói khác", new(SurveyAudienceType.MEMBERSHIP_PACKAGE, otherPackage));
        var answered = Survey("Đã trả lời", new(SurveyAudienceType.ALL_MEMBERS));
        db.SurveyParticipations.Add(new SurveyParticipation { SurveyId = answered.SurveyId, CompanyId = company });

        VoteEligibility Vote(string title, Guid eligible)
        {
            var v = new VotingSession { VotingSessionId = Guid.NewGuid(), TenantId = tenant, Title = title, Status = VotingSessionStatus.OPEN,
                OpensAt = now.AddHours(-1), ClosesAt = now.AddDays(2), ResultVisibility = VotingResultVisibility.INTERNAL_ONLY, DecisionRule = "NONE",
                EligibilitySnapshottedAt = now.AddHours(-1), CreatedAt = now.AddDays(-1), CreatedByAccountId = Guid.NewGuid() };
            var e = new VoteEligibility { VoteEligibilityId = Guid.NewGuid(), VotingSessionId = v.VotingSessionId, MembershipId = eligible, CreatedAt = now.AddHours(-1) };
            db.VotingSessions.Add(v);
            db.VoteEligibilities.Add(e);
            return e;
        }
        Vote("Biểu quyết đang mở", membership);
        Vote("Không có quyền", Guid.NewGuid());
        var voted = Vote("Đã bỏ phiếu", membership);
        db.VoteParticipations.Add(new VoteParticipation { VoteParticipationId = Guid.NewGuid(), VoteEligibilityId = voted.VoteEligibilityId, HasVoted = true, VotedAt = now });
        await db.SaveChangesAsync();

        var open = await new MemberOpportunityStore(db).ReadAsync(new ReadMemberOpportunitiesQuery(tenant, company, membership, [package]), default);

        Assert.Equal(["Hội thảo sắp tới"], open.Events.Select(e => e.Title));
        Assert.Equal(["Khảo sát chung", "Khảo sát gói của hội viên"], open.Surveys.Select(s => s.Title).Order());
        Assert.Equal(["Biểu quyết đang mở"], open.Votes.Select(v => v.Title));
        Assert.Empty((await new MemberOpportunityStore(db).ReadAsync(new ReadMemberOpportunitiesQuery(tenant, company, null, []), default)).Votes);
    }
}
