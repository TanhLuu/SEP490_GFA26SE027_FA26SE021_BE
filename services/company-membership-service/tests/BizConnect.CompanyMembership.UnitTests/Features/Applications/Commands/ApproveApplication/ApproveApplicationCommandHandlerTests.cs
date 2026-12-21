using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.ApproveApplication;

/// <summary>
/// Approving an open unexpired application creates or reopens membership as PENDING_FEE and counts reserved quota, without granting paid access.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ApproveApplicationCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private readonly FakePlatformQuota _quota = new();
    private MembershipApplication Seed(MembershipApplicationStatus status = MembershipApplicationStatus.SUBMITTED)
    {
        TestData.ApprovedBusiness(_store);
        return _store.Seed(new MembershipApplication
        {
            ApplicationId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            Status = status,
            SubmittedByAccountId = TestData.AccountId,
            CreatedAt = TestData.Now.AddDays(-1),
            UpdatedAt = TestData.Now.AddDays(-1),
            SubmittedAt = status == MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddHours(-1) : null,
            ExpiresAt = status == MembershipApplicationStatus.SUBMITTED ? TestData.Now.AddDays(29) : null,
            Version = 2
        });
    }

    private Task<MembershipApprovalResult> Approve(MembershipApplication row) =>
        new ApproveApplicationCommandHandler(new MembershipQuotaGuardActions(_store, _quota, _store), _store, _actor, _clock, new FakeMemberships(_store)).Handle(new(TestData.TenantId, row.ApplicationId, new() { Version = row.Version }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ApprovalReservesMembershipWithoutGrantingPaidAccess()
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

    [Trait("Type", "B")]
    [Fact]
    public async Task ReservedSlotsCountTowardApprovalLimit()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task ExistingActiveMembershipBlocksApproval()
    {
        var row = Seed();
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId, Status = MembershipStatus.ACTIVE, Version = 1 });

        await Expect.Failure(() => Approve(row), "MEMBERSHIP_ALREADY_EXISTS", 409);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, _store.Rows<MembershipApplication>().Single().Status);
        Assert.Single(_store.Rows<Membership>());
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.Equal(0, _store.Saves);
    }
}
