using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.ChangeCompanyStatus;

/// <summary>
/// Administrative suspension and restoration notify owners, release only the suspension owned by this company verification case, and give an overdue request a fresh deadline.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ChangeCompanyStatusCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private readonly FakeBilling _billing = new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store, _clock, _billing, Members());
    private Task<CompanyView> Change(bool restore = false, long version = 3, string reason = "Administrative legal review") =>
        new ChangeCompanyStatusCommandHandler(new CompanySuspensionActions(BillingActions(), _store, _actor, _clock)).Handle(new(TestData.CompanyId, restore, new() { Version = version, Reason = reason }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SuspendsVerifiedCompanyAndNotifiesOwners()
    {
        _store.Seed(TestData.Company());

        var result = await Change();

        Assert.Equal((CompanyStatus.SUSPENDED, 4L), (result.Status, result.Version));
        Assert.Equal("Administrative legal review", result.StatusReason);
        Assert.Equal(MembershipNotifications.CompanyStatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RestorationGivesAnOverdueRequestAFreshDeadline()
    {
        _store.Seed(TestData.Company(CompanyStatus.SUSPENDED));
        var request = _store.Seed(new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = TestData.CompanyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            Severity = VerificationSeverity.SUSPEND,
            SuspendedByCase = true,
            DueAt = TestData.Now.AddDays(-1),
            Version = 1
        });

        await Change(restore: true);

        var changed = _store.Rows<CompanyVerificationCase>().Single(x => x.CaseId == request.CaseId);
        // The enforcement pass only suspends a request that is overdue and not already owning a suspension.
        Assert.Equal((false, TestData.Now.AddDays(14)), (changed.SuspendedByCase, changed.DueAt));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ManualSuspensionReleasesOnlyThisCompanysVerificationOwnership()
    {
        _store.Seed(TestData.Company());
        var owned = _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, SuspendedByCase = true, Version = 1 });
        var other = _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), SuspendedByCase = true, Version = 1 });

        await Change();

        var changed = _store.Rows<CompanyVerificationCase>().Single(x => x.CaseId == owned.CaseId);
        Assert.False(changed.SuspendedByCase);
        Assert.Equal(2, changed.Version);
        Assert.True(other.SuspendedByCase);
        Assert.Equal(1, other.Version);
    }
}
