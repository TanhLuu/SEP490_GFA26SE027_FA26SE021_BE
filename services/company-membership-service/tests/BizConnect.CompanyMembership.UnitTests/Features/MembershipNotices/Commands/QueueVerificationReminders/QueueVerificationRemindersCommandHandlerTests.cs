using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands.QueueVerificationReminders;

public sealed class QueueVerificationRemindersCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();

    [Fact]
    public async Task QueuesDueReminderOnceAcrossRepeatedScans()
    {
        _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION, Status = VerificationCaseStatus.AWAITING_OWNER, DueAt = TestData.Now.AddDays(2), CreatedAt = TestData.Now.AddDays(-12), UpdatedAt = TestData.Now, Version = 1 });
        var scan = new FakeMaintenance(_store);
        var handler = new QueueVerificationRemindersCommandHandler(scan, _clock);

        Assert.Equal(1, await handler.Handle(new(), default));
        Assert.Equal(0, await handler.Handle(new(), default));
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(scan.Notices).EventType);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task EmptyStoreReturnsZero()
    {
        var scan = new FakeMaintenance(_store);
        Assert.Equal(0, await new QueueVerificationRemindersCommandHandler(scan, _clock).Handle(new(), default));
        Assert.Empty(scan.Notices);
    }

    [Fact]
    public async Task NullScanThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new QueueVerificationRemindersCommandHandler(null!, _clock).Handle(new(), default));
    }
}
