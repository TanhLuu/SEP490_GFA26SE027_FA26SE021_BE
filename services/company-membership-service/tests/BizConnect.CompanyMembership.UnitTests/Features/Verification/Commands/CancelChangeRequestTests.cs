using BizConnect.CompanyMembership.Application.Features.Verification;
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

    private Task<VerificationCaseView> Cancel(CompanyVerificationCase row, long? version = null) =>
        new CancelChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = version ?? row.Version }), default);

    [Fact, UnitCase("FN-022-03", "UTCID17", "N", Pre = "Change request SUBMITTED, not yet decided", Input = "Owner withdraws",
        Return = "Case CANCELLED", Exception = "None")]
    public async Task FN022_03_UTCID17_SubmittedRequestCanStillBeWithdrawn()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        var result = await Cancel(row);

        Assert.Equal(VerificationCaseStatus.CANCELLED, result.Case.Status);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID18", "A", Pre = "Change request already APPROVED", Input = "Owner withdraws",
        Return = "Decision kept", Exception = "BusinessException:409 INVALID_VERIFICATION_TRANSITION")]
    public async Task FN022_03_UTCID18_DecidedRequestCannotBeWithdrawn()
    {
        var row = _w.Seed(VerificationCaseStatus.APPROVED);

        await Expect.Failure(() => Cancel(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(VerificationCaseStatus.APPROVED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-03", "UTCID19", "A", Pre = "Change request at version 2", Input = "Withdraw with version 1 (stale)",
        Return = "Case unchanged", Exception = "BusinessException:409 CONCURRENCY_CONFLICT")]
    public async Task FN022_03_UTCID19_StaleWithdrawalIsRejected()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER);

        await Expect.Failure(() => Cancel(row, 1), "CONCURRENCY_CONFLICT", 409);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, row.Status);
    }
}
