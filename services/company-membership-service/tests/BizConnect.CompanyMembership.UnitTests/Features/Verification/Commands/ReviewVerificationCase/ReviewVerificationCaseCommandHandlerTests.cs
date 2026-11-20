using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.ReviewVerificationCase;

public sealed class ReviewVerificationCaseCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Execute(CompanyVerificationCase row, string action = "approve", long? version = null, bool suspend = false) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(row.CaseId, action, new() { Version = version ?? row.Version, Reason = "Decision after legal review", Suspend = suspend }), default);

    [Fact]
    public async Task ApprovalAppliesVerifiedChangeAndAuditsIt()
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

    [Fact]
    public async Task RejectionKeepsOriginalIdentity()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await Execute(row, "reject");

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Empty(_w.Store.Rows<CompanyProfileChange>());
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact]
    public async Task WithdrawalRestoresCaseOwnedSuspension()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row, "withdraw");

        Assert.Equal(VerificationCaseStatus.CANCELLED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
        Assert.Equal(2, _w.Store.Rows<OutboxMessage>().Count());
    }

    [Fact]
    public async Task StaleReviewCannotApplyChange()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Execute(row, version: 1), "CONCURRENCY_CONFLICT");
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    private Task<VerificationCaseView> Decide(Guid caseId, string action, string? reason, long version = 2, bool suspend = false) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(caseId, action, new() { Version = version, Reason = reason, Suspend = suspend }), default);

    [Fact]
    public async Task UnsubmittedCaseCannotBeApproved()
    {
        var row = _w.Seed();

        await Expect.Failure(() => Execute(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task RejectionReasonShorterThanFiveIsRejected()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row.CaseId, "reject", "Nope"), "VERIFICATION_REASON_REQUIRED", 400);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, row.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact]
    public async Task RejectedReverificationCanSuspendCompany()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Execute(row, "reject", suspend: true);

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal(CompanyStatus.SUSPENDED, _w.Store.Rows<Company>().Single().Status);
        Assert.Equal(TestData.Now, result.Case.DecidedAt);
    }

    [Fact]
    public async Task RejectionWithoutSuspendKeepsCompanyActive()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Execute(row, "reject");

        Assert.Equal(VerificationCaseStatus.REJECTED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }

    [Fact]
    public async Task ApprovedReverificationRestoresOwnedSuspension()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row);

        Assert.Equal(VerificationCaseStatus.APPROVED, result.Case.Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }

    [Fact]
    public async Task UnknownCaseIsNotFound()
    {
        _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(Guid.NewGuid(), "approve", null), "VERIFICATION_CASE_NOT_FOUND", 404);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task UnsupportedActionIsNotRouted()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Decide(row.CaseId, "escalate", null), "NOT_FOUND", 404);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, row.Status);
    }

    [Fact]
    public async Task DuplicateTaxIdCannotBeApproved()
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

    [Fact]
    public async Task WithdrawalKeepsSuspensionItDoesNotOwn()
    {
        var row = _w.Seed(kind: VerificationCaseKind.REVERIFICATION);
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        var result = await Execute(row, "withdraw");

        Assert.Equal(VerificationCaseStatus.CANCELLED, result.Case.Status);
        Assert.Equal(CompanyStatus.SUSPENDED, _w.Store.Rows<Company>().Single().Status);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
    }
}
