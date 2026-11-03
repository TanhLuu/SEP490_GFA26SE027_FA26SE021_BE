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
}
