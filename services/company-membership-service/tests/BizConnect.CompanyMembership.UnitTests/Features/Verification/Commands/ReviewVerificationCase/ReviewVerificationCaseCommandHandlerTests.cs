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

    private Task<VerificationCaseView> Execute(CompanyVerificationCase row, string action = "approve", long? version = null) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(row.CaseId, action, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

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

    [Theory]
    [InlineData("approve")]
    [InlineData("withdraw")]
    public async Task DecidingAnOldCaseDoesNotUndoASubsequentManualSuspension(string action)
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        var company = _w.Store.Rows<Company>().Single();
        company.Status = CompanyStatus.SUSPENDED;
        var suspension = _w.Suspension();
        await suspension.CompanyRestoreAsync(company.CompanyId, new() { Version = company.Version, Reason = "Manual restoration" }, default);
        await suspension.CompanySuspendAsync(company.CompanyId, new() { Version = company.Version, Reason = "A separate violation" }, default);
        row = _w.Store.Rows<CompanyVerificationCase>().Single();

        await Execute(row, action);

        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
        Assert.Equal("A separate violation", company.StatusReason);
        Assert.False(_w.Store.Rows<CompanyVerificationCase>().Single().SuspendedByCase);
    }

    [Fact]
    public async Task ApprovalStillRestoresASuspensionOwnedByItsCase()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        await Execute(row);

        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }


    [Fact]
    public async Task RejectingAReminderOnlyClosesIt()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.NOTICE;

        await Execute(row, "reject");

        Assert.Equal(VerificationCaseStatus.REJECTED, Assert.Single(_w.Store.Rows<CompanyVerificationCase>()).Status);
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }

    [Fact]
    public async Task RejectingAnEnforcedRequestSuspendsAndOpensOneRemediationRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.SUSPEND;

        await Execute(row, "reject");

        var cases = _w.Store.Rows<CompanyVerificationCase>().ToArray();
        var next = Assert.Single(cases, x => x.Status == VerificationCaseStatus.AWAITING_OWNER);
        Assert.Equal(VerificationCaseStatus.REJECTED, cases.Single(x => x.CaseId == row.CaseId).Status);
        Assert.Equal((VerificationSeverity.SUSPEND, true, TestData.Now.AddDays(14), TestData.AccountId), (next.Severity, next.SuspendedByCase, next.DueAt!.Value, next.OpenedByAccountId));
        Assert.Equal(["ESTABLISHMENT"], next.RequestedDocumentTypes);
        Assert.Equal(CompanyStatus.SUSPENDED, _w.Store.Rows<Company>().Single().Status);

        // Approving the remediation request lifts the suspension it took over.
        next.SubmittedAt = TestData.Now;
        next.Status = VerificationCaseStatus.SUBMITTED;
        await Execute(next, "approve");
        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }

    [Fact]
    public async Task TheNewRequestKeepsTheFullReasonInItsHistory()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.SUSPEND;
        var reason = new string('r', 2000);

        await new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(row.CaseId, "reject", new() { Version = row.Version, Reason = reason }), default);

        var next = _w.Store.Rows<CompanyVerificationCase>().Single(x => x.Status == VerificationCaseStatus.AWAITING_OWNER);
        Assert.Equal(reason, _w.Store.Rows<CompanyVerificationHistory>().Single(x => x.CaseId == next.CaseId).Reason);
    }

    [Fact]
    public async Task RejectingWhileSuspendedHandsTheCaseOwnedSuspensionToTheNewRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        (row.Severity, row.SuspendedByCase) = (VerificationSeverity.SUSPEND, true);
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        await Execute(row, "reject");

        var cases = _w.Store.Rows<CompanyVerificationCase>().ToArray();
        Assert.False(cases.Single(x => x.CaseId == row.CaseId).SuspendedByCase);
        Assert.True(cases.Single(x => x.Status == VerificationCaseStatus.AWAITING_OWNER).SuspendedByCase);
    }

    [Fact]
    public async Task RejectingNeverTakesOverAManualSuspension()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.SUSPEND;
        var company = _w.Store.Rows<Company>().Single();
        (company.Status, company.StatusReason) = (CompanyStatus.SUSPENDED, "A separate violation");

        await Execute(row, "reject");

        Assert.False(_w.Store.Rows<CompanyVerificationCase>().Single(x => x.Status == VerificationCaseStatus.AWAITING_OWNER).SuspendedByCase);
        Assert.Equal("A separate violation", company.StatusReason);
    }

    private Task<VerificationCaseView> Decide(Guid caseId, string action, string? reason, long version = 2) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(caseId, action, new() { Version = version, Reason = reason }), default);


}
