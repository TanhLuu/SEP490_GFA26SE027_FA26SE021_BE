using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.OpenReverification;

/// <summary>
/// Only a Super Admin may open a reverification for a verified company. Deadlines are bounded, a mandatory document type is always enforced and only one case may be open.
/// </summary>
[Trait("Scope", "Core")]
public sealed class OpenReverificationCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private readonly FakeDocuments _files = new();
    private CompanySuspensionActions Suspension() => new(new BillingInvoiceStatusHandlerActions(_store, _clock, new FakeBilling(), new FakeMemberships(_store)), _store, _actor, _clock);
    private CompanyVerificationActions Actions() => new(Suspension(), _store, _actor, _clock, _files, _store, new FakeRegistrations(_store), new FakeVerifications(_store));

    private Task<VerificationCaseView> Open(int days = 14, VerificationSeverity severity = VerificationSeverity.NOTICE) =>
        new OpenReverificationCommandHandler(Actions(), _store, _actor, _clock).Handle(new(TestData.CompanyId, new()
        {
            Reason = "Renew legal establishment evidence",
            DocumentTypes = ["ESTABLISHMENT"],
            DueDays = days,
            Severity = severity
        }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OpensRequestedChecklistAndDeadline()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(TestData.DocumentType());

        var result = await Open();

        Assert.Equal((VerificationCaseKind.REVERIFICATION, TestData.Now.AddDays(14)), (result.Case.Kind, result.Case.DueAt));
        Assert.Single(result.RequestedDocuments);
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DeadlineBeyondFourteenDaysIsRejected()
    {
        await Expect.Failure(() => Open(15), "VERIFICATION_DUE_DAYS_INVALID");
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task MandatoryDocumentIsAlwaysEnforced()
    {
        TestData.ApprovedBusiness(_store);
        var type = _store.Seed(TestData.DocumentType());
        type.IsRequired = true;

        var result = await Open(severity: VerificationSeverity.NOTICE);

        Assert.Equal(VerificationSeverity.SUSPEND, result.Case.Severity);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ZeroDayDeadlineIsRejected()
    {
        await Expect.Failure(() => Open(0), "VERIFICATION_DUE_DAYS_INVALID", 400);
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _store.Saves);
    }
}
