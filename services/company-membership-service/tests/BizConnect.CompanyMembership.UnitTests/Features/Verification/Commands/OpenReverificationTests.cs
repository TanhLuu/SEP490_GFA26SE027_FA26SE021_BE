using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-02 Require company reverification (SA)
public sealed class OpenReverificationTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeDocuments _files=new();
    private CompanySuspensionActions Suspension() => new(new BillingInvoiceStatusHandlerActions(_store,_clock,new FakeBilling(),new FakeMemberships(_store)),_store,_actor,_clock);
    private CompanyVerificationActions Actions() => new(Suspension(),_store,_actor,_clock,_files,_store,new FakeRegistrations(_store),new FakeVerifications(_store));

    private Task<VerificationCaseView> Open(int days = 14, VerificationSeverity severity = VerificationSeverity.NOTICE) =>
        new OpenReverificationCommandHandler(Suspension(), Actions(), _store, _actor, _clock).Handle(new(TestData.CompanyId, new() { Reason = "Renew legal establishment evidence", DocumentTypes = ["ESTABLISHMENT"], DueDays = days, Severity = severity }), default);

    [Fact, UnitCase("FN-022-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_02_UTCID01_OpensRequestedChecklistAndDeadline()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(TestData.DocumentType());

        var result = await Open();

        Assert.Equal((VerificationCaseKind.REVERIFICATION, TestData.Now.AddDays(14)), (result.Case.Kind, result.Case.DueAt));
        Assert.Single(result.RequestedDocuments);
        Assert.Equal(MembershipNotifications.VerificationUpdated, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-022-02", "UTCID02", "N", Pre = "Valid stored state", Input = "SUSPEND severity",
        Return = "Company suspended with case ownership", Exception = "None")]
    public async Task FN022_02_UTCID02_SuspendingCaseOwnsOnlyItsOwnSuspension()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(TestData.DocumentType());

        var result = await Open(severity: VerificationSeverity.SUSPEND);

        Assert.True(result.Case.SuspendedByCase);
        Assert.Equal(CompanyStatus.SUSPENDED, _store.Rows<Company>().Single().Status);
        Assert.Equal(2, _store.Rows<OutboxMessage>().Count());
    }

    [Fact, UnitCase("FN-022-02", "UTCID03", "B", Pre = "Valid stored state", Input = "DueDays 91",
        Return = "No case", Exception = "BusinessException:400")]
    public async Task FN022_02_UTCID03_DeadlineBeyondNinetyDaysIsRejected()
    {
        await Expect.Failure(() => Open(91), "VERIFICATION_DUE_DAYS_INVALID");
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-022-02", "UTCID04", "B", Pre = "Approved active company", Input = "Reason of 9 characters (min 10)",
        Return = "No case", Exception = "BusinessException:400 VERIFICATION_REASON_REQUIRED")]
    public async Task FN022_02_UTCID04_ReasonShorterThanTenIsRejected()
    {
        TestData.ApprovedBusiness(_store);

        await Expect.Failure(() => new OpenReverificationCommandHandler(Suspension(), Actions(), _store, _actor, _clock)
            .Handle(new(TestData.CompanyId, new() { Reason = "Too short", DocumentTypes = ["ESTABLISHMENT"], DueDays = 14, Severity = VerificationSeverity.NOTICE }), default), "VERIFICATION_REASON_REQUIRED", 400);
        Assert.Empty(_store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-02", "UTCID05", "A", Pre = "A reverification case is already awaiting the owner", Input = "Open another reverification",
        Return = "Only the first case exists", Exception = "BusinessException:409 VERIFICATION_CASE_ALREADY_OPEN")]
    public async Task FN022_02_UTCID05_SecondOpenCaseIsRejected()
    {
        TestData.ApprovedBusiness(_store);
        _store.Seed(TestData.DocumentType());
        await Open();

        await Expect.Failure(() => Open(), "VERIFICATION_CASE_ALREADY_OPEN", 409);
        Assert.Single(_store.Rows<CompanyVerificationCase>());
        Assert.Equal(1, _store.Saves);
    }
}
