using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-04 Review change/reverification cases (SA)
public sealed class ReviewVerificationCaseTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Execute(CompanyVerificationCase row, string action = "approve", long? version = null, bool suspend = false) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(row.CaseId, action, new() { Version = version ?? row.Version, Reason = "Decision after legal review", Suspend = suspend }), default);

    [Fact, UnitCase("FN-022-04", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_04_UTCID03_ApprovalAppliesVerifiedChangeAndAuditsIt()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await Execute(row);

        Assert.Equal(VerificationCaseStatus.APPROVED, result.Case.Status);
        Assert.Equal("New business name", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Equal("DISPLAY_NAME", Assert.Single(_w.Store.Rows<CompanyProfileChange>()).Field);
        Assert.Equal(TestData.AccountId, result.Case.DecidedByAccountId);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID04", "N", Pre = "Valid stored state", Input = "Start review",
        Return = "Case under review; company unchanged", Exception = "None")]
    public async Task FN022_04_UTCID04_StartsReviewWithoutApplyingProposal()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await Execute(row, "start-review");

        Assert.Equal(VerificationCaseStatus.UNDER_REVIEW, result.Case.Status);
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Empty(_w.Store.Rows<CompanyProfileChange>());
    }

    [Fact, UnitCase("FN-022-04", "UTCID05", "N", Pre = "Valid stored state", Input = "Reject submitted change",
        Return = "Proposal rejected without profile edit", Exception = "None")]
    public async Task FN022_04_UTCID05_RejectionKeepsOriginalIdentity()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await Execute(row, "reject");

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Empty(_w.Store.Rows<CompanyProfileChange>());
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-022-04", "UTCID06", "N", Pre = "Open reverification owns suspension", Input = "Platform withdraws request",
        Return = "Company restored and case cancelled", Exception = "None")]
    public async Task FN022_04_UTCID06_WithdrawalRestoresCaseOwnedSuspension()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row, "withdraw");

        Assert.Equal(VerificationCaseStatus.CANCELLED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
        Assert.Equal(2, _w.Store.Rows<OutboxMessage>().Count());
    }

    [Fact, UnitCase("FN-022-04", "UTCID07", "A", Pre = "Valid stored state", Input = "Stale case version",
        Return = "No approval or profile change", Exception = "BusinessException:409")]
    public async Task FN022_04_UTCID07_StaleReviewCannotApplyChange()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Execute(row, version: 1), "CONCURRENCY_CONFLICT");
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    private Task<VerificationCaseView> Decide(Guid caseId, string action, string? reason, long version = 2, bool suspend = false) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(caseId, action, new() { Version = version, Reason = reason, Suspend = suspend }), default);

    [Fact, UnitCase("FN-022-04", "UTCID12", "A", Pre = "Change request still AWAITING_OWNER", Input = "Approve",
        Return = "Profile unchanged; nothing saved", Exception = "BusinessException:409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_04_UTCID12_UnsubmittedCaseCannotBeApproved()
    {
        var row = _w.Seed();

        await Expect.Failure(() => Execute(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID13", "B", Pre = "Submitted change request", Input = "Reject with 4-character reason (min 5)",
        Return = "Case stays SUBMITTED", Exception = "BusinessException:400 VERIFICATION_REASON_REQUIRED")]
    public async Task FN022_04_UTCID13_RejectionReasonShorterThanFiveIsRejected()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row.CaseId, "reject", "Nope"), "VERIFICATION_REASON_REQUIRED", 400);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, row.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-022-04", "UTCID14", "N", Pre = "Submitted reverification; company ACTIVE", Input = "Reject with Suspend=true",
        Return = "Case REJECTED and company SUSPENDED", Exception = "None")]
    public async Task FN022_04_UTCID14_RejectedReverificationCanSuspendCompany()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Execute(row, "reject", suspend: true);

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal(CompanyStatus.SUSPENDED, _w.Store.Rows<Company>().Single().Status);
        Assert.Equal(TestData.Now, result.Case.DecidedAt);
    }

    [Fact, UnitCase("FN-022-04", "UTCID15", "N", Pre = "Submitted reverification; company ACTIVE", Input = "Reject with Suspend=false",
        Return = "Case REJECTED; company stays ACTIVE", Exception = "None")]
    public async Task FN022_04_UTCID15_RejectionWithoutSuspendKeepsCompanyActive()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Execute(row, "reject");

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-022-04", "UTCID16", "N", Pre = "Submitted reverification that suspended the company", Input = "Approve",
        Return = "Case APPROVED and company restored to ACTIVE", Exception = "None")]
    public async Task FN022_04_UTCID16_ApprovedReverificationRestoresOwnedSuspension()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row);

        Assert.Equal(VerificationCaseStatus.APPROVED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }

    [Fact, UnitCase("FN-022-04", "UTCID17", "A", Pre = "One stored case", Input = "Unknown case id",
        Return = "Nothing saved", Exception = "BusinessException:404 VERIFICATION_CASE_NOT_FOUND")]
    public async Task FN022_04_UTCID17_UnknownCaseIsNotFound()
    {
        _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(Guid.NewGuid(), "approve", null), "VERIFICATION_CASE_NOT_FOUND", 404);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID18", "A", Pre = "Submitted change request", Input = "Unsupported action escalate",
        Return = "Case unchanged", Exception = "BusinessException:404 NOT_FOUND")]
    public async Task FN022_04_UTCID18_UnsupportedActionIsNotRouted()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row.CaseId, "escalate", null), "NOT_FOUND", 404);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, row.Status);
    }

    [Fact, UnitCase("FN-022-04", "UTCID19", "A", Pre = "Submitted owner change request", Input = "Platform withdraw",
        Return = "Case unchanged (only reverification can be withdrawn)", Exception = "BusinessException:409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_04_UTCID19_ChangeRequestCannotBeWithdrawnByPlatform()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Execute(row, "withdraw"), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID20", "A", Pre = "Case already UNDER_REVIEW", Input = "Start review again",
        Return = "Nothing saved", Exception = "BusinessException:409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_04_UTCID20_ReviewCannotStartTwice()
    {
        var row = _w.Seed(VerificationCaseStatus.UNDER_REVIEW);

        await Expect.Failure(() => Execute(row, "start-review"), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID21", "N", Pre = "Change request UNDER_REVIEW", Input = "Approve with blank note",
        Return = "APPROVED with no decision note; decision time stamped", Exception = "None")]
    public async Task FN022_04_UTCID21_ApprovalNoteIsOptional()
    {
        var row = _w.Seed(VerificationCaseStatus.UNDER_REVIEW);

        var result = await Decide(row.CaseId, "approve", "  ");

        Assert.Equal(VerificationCaseStatus.APPROVED, result.Case.Status);
        Assert.Null(result.Case.DecisionReason);
        Assert.Equal(TestData.Now, result.Case.DecidedAt);
    }

    [Fact, UnitCase("FN-022-04", "UTCID22", "A", Pre = "Proposed tax id already belongs to another company", Input = "Approve change request",
        Return = "Tax id not changed", Exception = "BusinessException:409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN022_04_UTCID22_DuplicateTaxIdCannotBeApproved()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        other.TaxId = "0987654321";
        _w.Store.Seed(other);
        row.ProposedTaxId = "0987654321";

        await Expect.Failure(() => Execute(row), "COMPANY_TAX_ID_IN_USE", 409);
        Assert.Equal("0123456789", _w.Store.Rows<Company>().Single(x => x.CompanyId == TestData.CompanyId).TaxId);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID23", "N", Pre = "Reverification open; company SUSPENDED for another reason", Input = "Platform withdraw",
        Return = "Case CANCELLED; foreign suspension kept", Exception = "None")]
    public async Task FN022_04_UTCID23_WithdrawalKeepsSuspensionItDoesNotOwn()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row, "withdraw");

        Assert.Equal(VerificationCaseStatus.CANCELLED, result.Case.Status);
        Assert.Equal(CompanyStatus.SUSPENDED, _w.Store.Rows<Company>().Single().Status);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }
}
