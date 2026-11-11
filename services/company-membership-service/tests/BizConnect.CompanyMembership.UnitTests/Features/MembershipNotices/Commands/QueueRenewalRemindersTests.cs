using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands;

// FN-030-04 Configure renewal reminder policy
public sealed class QueueRenewalRemindersTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();

    [Fact, UnitCase("FN-030-04", "UTCID06", "B", Pre = "Default thresholds 7 and 1 days; membership ends in 8 days", Input = "Scanner tick",
        Return = "Nothing queued yet", Exception = "None")]
    public async Task FN030_04_UTCID06_MembershipBeyondWidestThresholdIsNotReminded()
    {
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId, Status = MembershipStatus.ACTIVE, StartsAt = TestData.Now.AddMonths(-1), EndsAt = TestData.Now.AddDays(8), CreatedAt = TestData.Now.AddMonths(-1), UpdatedAt = TestData.Now, Version = 1 });
        var scan = new FakeMaintenance(_store);

        Assert.Equal(0, await new QueueRenewalRemindersCommandHandler(scan, _clock).Handle(new(), default));
        Assert.Empty(scan.Notices);
    }
}
