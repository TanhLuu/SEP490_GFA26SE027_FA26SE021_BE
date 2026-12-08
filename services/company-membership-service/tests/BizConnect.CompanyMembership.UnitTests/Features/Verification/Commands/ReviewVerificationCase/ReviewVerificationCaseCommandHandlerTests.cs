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


    private Task<VerificationCaseView> Decide(Guid caseId, string action, string? reason, long version = 2, bool suspend = false) =>
        new ReviewVerificationCaseCommandHandler(_w.Actions()).Handle(new(caseId, action, new() { Version = version, Reason = reason, Suspend = suspend }), default);


}
