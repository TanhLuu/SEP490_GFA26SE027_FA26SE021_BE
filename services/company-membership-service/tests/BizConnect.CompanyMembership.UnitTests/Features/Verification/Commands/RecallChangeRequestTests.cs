using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a case
public sealed class RecallChangeRequestTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-03", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID05_MovesOwnedChangeRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await new RecallChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, 3L), (result.Case.Status, result.Case.Version));
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, Assert.Single(_w.Store.Rows<CompanyVerificationHistory>()).ToStatus);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID06", "A", Pre = "Platform-owned reverification", Input = "Valid request",
        Return = "Case retained", Exception = "BusinessException:409")]
    public async Task FN022_03_UTCID06_OwnerCannotWithdrawPlatformReverification()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED, VerificationCaseKind.REVERIFICATION);

        await Expect.Failure(() => new RecallChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default), "INVALID_VERIFICATION_TRANSITION");
        Assert.Empty(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
