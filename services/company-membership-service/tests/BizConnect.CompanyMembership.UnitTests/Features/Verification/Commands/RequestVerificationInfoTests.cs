using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-04 Review change/reverification cases (SA)
public sealed class RequestVerificationInfoTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Request(CompanyVerificationCase row) =>
        new RequestVerificationInfoCommandHandler(_w.Actions(), _w.Store).Handle(new(row.CaseId, new() { Version = row.Version, Reason = "Please provide a newer certificate", DueDays = 7 }), default);

    [Fact, UnitCase("FN-022-04", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_04_UTCID01_ReturnsReverificationAndRestartsDeadline()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        var result = await Request(row);

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, TestData.Now.AddDays(7)), (result.Case.Status, result.Case.DueAt));
        Assert.Equal("Please provide a newer certificate", result.Case.DecisionReason);
        Assert.Single(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-04", "UTCID02", "A", Pre = "Caller is business owner", Input = "Valid request",
        Return = "No platform decision", Exception = "BusinessException:403")]
    public async Task FN022_04_UTCID02_NonAdminCannotReturnDossier()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);
        _w.Actor.SuperAdmin = false;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Request(row));

        Assert.Equal(403, error.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
