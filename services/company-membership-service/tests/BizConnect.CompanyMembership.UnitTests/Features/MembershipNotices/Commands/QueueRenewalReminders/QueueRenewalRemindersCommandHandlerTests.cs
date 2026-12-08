using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands.QueueRenewalReminders;

public sealed class QueueRenewalRemindersCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();

    [Fact]
    public async Task MembershipBeyondWidestThresholdIsNotReminded()
    {
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId, Status = MembershipStatus.ACTIVE, StartsAt = TestData.Now.AddMonths(-1), EndsAt = TestData.Now.AddDays(8), CreatedAt = TestData.Now.AddMonths(-1), UpdatedAt = TestData.Now, Version = 1 });
        var scan = new FakeMaintenance(_store);

        Assert.Equal(0, await new QueueRenewalRemindersCommandHandler(scan, _clock).Handle(new(), default));
        Assert.Empty(scan.Notices);
    }

    [Fact]
    public async Task EmptyStoreReturnsZero()
    {
        var scan = new FakeMaintenance(_store);
        Assert.Equal(0, await new QueueRenewalRemindersCommandHandler(scan, _clock).Handle(new(), default));
        Assert.Empty(scan.Notices);
    }

    [Fact]
    public async Task NullScanThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new QueueRenewalRemindersCommandHandler(null!, _clock).Handle(new(), default));
    }
}
