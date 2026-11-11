using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-02 View and review membership applications
public sealed class ApproveApplicationTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakePlatformQuota _quota=new();
    private MembershipApplication Seed(MembershipApplicationStatus status=MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication { ApplicationId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,Status=status,SubmittedByAccountId=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),SubmittedAt=status==MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,Version=2 });
    }

    private Task<MembershipApprovalResult> Approve(MembershipApplication row) =>
        new ApproveApplicationCommandHandler(new MembershipQuotaGuardActions(_store, _quota, _store), _store, _actor, _clock, new FakeMemberships(_store)).Handle(new(TestData.TenantId, row.ApplicationId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-025-02", "UTCID01", "N", Pre = "Application SUBMITTED", Input = "AA approves the application",
        Return = "Application APPROVED; membership PENDING_FEE without package or activation; history and notice recorded", Exception = "None")]
    public async Task FN025_02_UTCID01_ApprovalReservesMembershipWithoutGrantingPaidAccess()
    {
        var row = Seed();

        var result = await Approve(row);

        Assert.Equal((MembershipApplicationStatus.APPROVED, MembershipStatus.PENDING_FEE, "AWAITING_PACKAGE_SELECTION"), (result.Application.Status, result.Membership.Status, result.InvoiceProvisioningStatus));
        Assert.Null(result.Membership.PackageId);
        Assert.Null(result.Membership.ActivatedAt);
        Assert.Equal(row.ApplicationId, result.Membership.SourceId);
        Assert.Single(_store.Rows<MembershipHistory>());
        Assert.Single(_store.Rows<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-025-02", "UTCID07", "B", Pre = "One pending-fee member occupies the only quota slot", Input = "Approve another company",
        Return = "No extra reserved membership", Exception = "BusinessException:409")]
    public async Task FN025_02_UTCID07_ReservedSlotsCountTowardApprovalLimit()
    {
        var row = Seed();
        _quota.Members = 1;
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        other.TaxId = "9876543210";
        _store.Seed(other);
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = other.CompanyId, Status = MembershipStatus.PENDING_FEE });

        await Expect.Failure(() => Approve(row), "MEMBERSHIP_QUOTA_EXCEEDED");
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, _store.Rows<MembershipApplication>().Single().Status);
        Assert.Single(_store.Rows<Membership>());
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-025-02", "UTCID04", "A", Pre = "Application still DRAFT", Input = "AA approves it",
        Return = "No membership created; nothing saved", Exception = "BusinessException 409 INVALID_APPLICATION_TRANSITION")]
    public async Task FN025_02_UTCID04_DraftCannotBeApproved()
    {
        var row = Seed(MembershipApplicationStatus.DRAFT);

        await Expect.Failure(() => Approve(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Empty(_store.Rows<Membership>());
        Assert.Equal(0, _store.Saves);
    }
}
