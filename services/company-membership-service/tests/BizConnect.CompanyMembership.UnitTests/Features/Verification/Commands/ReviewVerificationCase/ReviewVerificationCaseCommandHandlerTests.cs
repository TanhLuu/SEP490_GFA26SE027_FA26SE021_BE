using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.ReviewVerificationCase;

/// <summary>
/// Approving, rejecting or withdrawing a case applies verified change or suspension rules. Only a suspension owned by the case may be lifted.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReviewVerificationCaseCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Execute(CompanyVerificationCase row, string action = "approve", long? version = null) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(row.CaseId, action, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task ApprovalStillRestoresASuspensionOwnedByItsCase()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        await Execute(row);

        Assert.Equal(CompanyStatus.ACTIVE, _w.Store.Rows<Company>().Single().Status);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RejectingAnEnforcedRequestSuspendsAndOpensOneRemediationRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.SUSPEND;
        _w.Store.Rows<RegistrationDocumentType>().Single().IsRequired = true;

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

    [Trait("Type", "N")]
    [Fact]
    public async Task RejectingNeverTakesOverAManualSuspension()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);
        row.Severity = VerificationSeverity.SUSPEND;
        _w.Store.Rows<RegistrationDocumentType>().Single().IsRequired = true;
        var company = _w.Store.Rows<Company>().Single();
        (company.Status, company.StatusReason) = (CompanyStatus.SUSPENDED, "A separate violation");

        await Execute(row, "reject");

        Assert.False(_w.Store.Rows<CompanyVerificationCase>().Single(x => x.Status == VerificationCaseStatus.AWAITING_OWNER).SuspendedByCase);
        Assert.Equal("A separate violation", company.StatusReason);
    }
}
