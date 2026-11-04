using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-01 Create and submit an information change request
public sealed class SubmitVerificationCaseTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Submit(CompanyVerificationCase row) =>
        new SubmitVerificationCaseCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-022-01", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_01_UTCID04_SubmitsChangedDisplayNameWithoutLegalEvidence()
    {
        var row = _w.Seed();

        var result = await Submit(row);

        Assert.Equal((VerificationCaseStatus.SUBMITTED, TestData.Now), (result.Case.Status, result.Case.SubmittedAt));
        Assert.Single(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID05", "A", Pre = "Legal name proposal without documents", Input = "Valid request",
        Return = "No submission", Exception = "BusinessException:400")]
    public async Task FN022_01_UTCID05_LegalIdentityChangeNeedsEvidence()
    {
        var row = _w.Seed();
        row.ProposedLegalName = "New legal trading company";

        await Expect.Failure(() => Submit(row), "LEGAL_CHANGE_DOCUMENT_REQUIRED");
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, _w.Store.Rows<CompanyVerificationCase>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID06", "A", Pre = "Requested establishment certificate missing", Input = "Valid request",
        Return = "No submission", Exception = "BusinessException:400")]
    public async Task FN022_01_UTCID06_RequestedReverificationTypesMustBePresent()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);

        await Expect.Failure(() => Submit(row), "REQUESTED_DOCUMENTS_MISSING");
        Assert.Empty(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID07", "A", Pre = "Platform returned case; no newer edit or file", Input = "Valid request",
        Return = "No unchanged resubmission", Exception = "BusinessException:400")]
    public async Task FN022_01_UTCID07_ReturnedCaseRequiresActualSupplement()
    {
        var row = _w.Seed();
        row.SubmittedAt = TestData.Now.AddDays(-1);
        _w.Store.Seed(new CompanyVerificationHistory { HistoryId = Guid.NewGuid(), CaseId = row.CaseId, ToStatus = VerificationCaseStatus.AWAITING_OWNER, Reason = "Please supplement", ChangedAt = TestData.Now.AddHours(-1) });

        await Expect.Failure(() => Submit(row), "VERIFICATION_SUPPLEMENT_REQUIRED");
        Assert.Equal(0, _w.Store.Saves);
    }
}
