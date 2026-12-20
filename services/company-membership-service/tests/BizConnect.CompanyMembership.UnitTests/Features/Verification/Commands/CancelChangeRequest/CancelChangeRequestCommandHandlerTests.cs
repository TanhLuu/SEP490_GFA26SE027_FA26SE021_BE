using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.CancelChangeRequest;

/// <summary>
/// Only the owner own open change request can be cancelled. Reverifications and decided cases are not owner-cancellable.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelChangeRequestCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public async Task DecidedRequestCannotBeWithdrawn()
    {
        var row = _w.Seed(VerificationCaseStatus.APPROVED);

        await Expect.Failure(() => Cancel(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(VerificationCaseStatus.APPROVED, row.Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OwnerCannotCancelAReverification()
    {
        var row = _w.Seed(VerificationCaseStatus.AWAITING_OWNER, VerificationCaseKind.REVERIFICATION);

        await Expect.Failure(() => Cancel(row), "INVALID_VERIFICATION_TRANSITION", 409);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, _w.Store.Rows<CompanyVerificationCase>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }
}
