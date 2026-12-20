using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands.MembershipRestore;

/// <summary>
/// A suspended membership can be restored only when quota is available and a paid term or received payment exists. Expired access is never restored for free.
/// </summary>
[Trait("Scope", "Core")]
public sealed class MembershipRestoreCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private readonly FakeBilling _billing = new();
    private readonly FakePlatformQuota _quota = new();
    private FakeMemberships Members() => new(_store);
    private MembershipQuotaGuardActions Guard() => new(_store, _quota, _store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store, _clock, _billing, Members());
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }
    private MembershipDisplayReaderActions Display() => new(_store, _clock);
    private MembershipLifecycleActions Lifecycle() => new(_store, _actor, _clock, _store, Members(), Display());

    private Task<MembershipView> Restore(Membership row, long? version = null) =>
        new MembershipRestoreCommandHandler(Guard(), BillingActions(), Lifecycle(), _store, _actor, _clock).Handle(new(TestData.TenantId, row.MembershipId, new() { Version = version ?? row.Version }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task QuotaMustBeAvailableBeforeRestoringActiveAccess()
    {
        var row = ActiveMember();
        row.Status = MembershipStatus.SUSPENDED;
        _quota.Members = 0;

        await Expect.Failure(() => Restore(row), "MEMBERSHIP_QUOTA_EXCEEDED");
        Assert.Equal(MembershipStatus.SUSPENDED, _store.Rows<Membership>().Single().Status);
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RestoresSuspendedMembershipWithPaidTerm()
    {
        var row = ActiveMember();
        row.Status = MembershipStatus.SUSPENDED;

        var result = await Restore(row);

        Assert.Equal(MembershipStatus.ACTIVE, result.Status);
        Assert.Contains(_store.Rows<MembershipHistory>(), h => h.EventType == "RESTORED");
        Assert.Equal(1, _store.Saves);
    }
}
