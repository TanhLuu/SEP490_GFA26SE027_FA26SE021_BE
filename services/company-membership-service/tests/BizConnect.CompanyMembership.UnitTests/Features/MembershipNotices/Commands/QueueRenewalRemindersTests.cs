using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands;

// FN-030-05 Deliver membership lifecycle and renewal notifications
public sealed class QueueRenewalRemindersTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();

    [Fact, UnitCase("FN-030-05", "UTCID02", "N", Pre = "Eligible record approaching deadline", Input = "Two identical scanner ticks",
        Return = "One deterministic outbox event", Exception = "None")]
    public async Task FN030_05_UTCID02_QueuesDueReminderOnceAcrossRepeatedScans()
    {
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId, Status = MembershipStatus.ACTIVE, StartsAt = TestData.Now.AddMonths(-1), EndsAt = TestData.Now.AddHours(12), CreatedAt = TestData.Now.AddMonths(-1), UpdatedAt = TestData.Now, Version = 1 });
        var scan = new FakeMaintenance(_store);
        var handler = new QueueRenewalRemindersCommandHandler(scan, _clock);

        Assert.Equal(1, await handler.Handle(new(), default));
        Assert.Equal(0, await handler.Handle(new(), default));
        Assert.Equal(MembershipNotifications.RenewalDue, Assert.Single(scan.Notices).EventType);
        Assert.Equal(0, _store.Saves);
    }
}
