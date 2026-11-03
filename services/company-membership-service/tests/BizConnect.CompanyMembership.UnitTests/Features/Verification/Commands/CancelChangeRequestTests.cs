using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a case
public sealed class CancelChangeRequestTests
{
    private readonly VerificationWorld _w = new();

    [Fact, UnitCase("FN-022-03", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID01_MovesOwnedChangeRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER);

        var result = await new CancelChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

        Assert.Equal((VerificationCaseStatus.CANCELLED, 3L), (result.Case.Status, result.Case.Version));
        Assert.Equal(VerificationCaseStatus.CANCELLED, Assert.Single(_w.Store.Rows<CompanyVerificationHistory>()).ToStatus);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID02", "A", Pre = "Platform-owned reverification", Input = "Valid request",
        Return = "Case retained", Exception = "BusinessException:409")]
    public async Task FN022_03_UTCID02_OwnerCannotWithdrawPlatformReverification()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER, VerificationCaseKind.REVERIFICATION);

        await Expect.Failure(() => new CancelChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default), "INVALID_VERIFICATION_TRANSITION");
        Assert.Empty(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
