using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands;

// FN-030-04 Configure renewal reminder policy
public sealed class QueueVerificationRemindersTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();

    [Fact, UnitCase("FN-030-04", "UTCID04", "N", Pre = "Eligible record approaching deadline", Input = "Two identical scanner ticks",
        Return = "One deterministic outbox event", Exception = "None")]
    public async Task FN030_04_UTCID04_QueuesDueReminderOnceAcrossRepeatedScans()
    {
        _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION, Status = VerificationCaseStatus.AWAITING_OWNER, DueAt = TestData.Now.AddDays(2), CreatedAt = TestData.Now.AddDays(-12), UpdatedAt = TestData.Now, Version = 1 });
        var scan = new FakeMaintenance(_store);
        var handler = new QueueVerificationRemindersCommandHandler(scan, _clock);

        Assert.Equal(1, await handler.Handle(new(), default));
        Assert.Equal(0, await handler.Handle(new(), default));
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(scan.Notices).EventType);
        Assert.Equal(0, _store.Saves);
    }
}
