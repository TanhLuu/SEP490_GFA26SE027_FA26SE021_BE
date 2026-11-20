using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.CancelChangeRequest;

public sealed class CancelChangeRequestCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    [Fact]
    public async Task MovesOwnedChangeRequest()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER);

        var result = await new CancelChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

        Assert.Equal((VerificationCaseStatus.CANCELLED, 3L), (result.Case.Status, result.Case.Version));
        Assert.Equal(VerificationCaseStatus.CANCELLED, Assert.Single(_w.Store.Rows<CompanyVerificationHistory>()).ToStatus);
        Assert.Equal(1, _w.Store.Saves);
    }

    private Task<VerificationCaseView> Cancel(CompanyVerificationCase row, long? version = null) =>
        new CancelChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = version ?? row.Version }), default);

    [Fact]
    public async Task DecidedRequestCannotBeWithdrawn()
    {
        var row = _w.Seed(VerificationCaseStatus.APPROVED);

        await Expect.Failure(() => Cancel(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(VerificationCaseStatus.APPROVED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task StaleWithdrawalIsRejected()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER);

        await Expect.Failure(() => Cancel(row, 1), "CONCURRENCY_CONFLICT", 409);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, row.Status);
    }
}
