using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.UpdateChangeRequest;

/// <summary>
/// Only an editable change request can be updated. Stale versions and non-editable statuses are rejected without changing the proposal.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateChangeRequestCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Update(CompanyVerificationCase row, long version = 2) =>
        new UpdateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new()
        {
            Version = version,
            Reason = "Updated trading identity",
            DisplayName = "Revised business name"
        }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReplacesEditableProposalAndAdvancesVersion()
    {
        var row = _w.Seed();

        var result = await Update(row);

        Assert.Equal(("Revised business name", 3L), (result.Case.ProposedDisplayName, result.Case.Version));
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SubmittedCaseCannotBeEdited()
    {
        var row = _w.Seed(VerificationCaseStatus.SUBMITTED);

        await Expect.Failure(() => Update(row), "VERIFICATION_CASE_NOT_EDITABLE", 409);
        Assert.Equal("New business name", _w.Store.Rows<CompanyVerificationCase>().Single().ProposedDisplayName);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var row = _w.Seed();
        await Expect.Failure(() => Update(row, version: 0), "CONCURRENCY_CONFLICT", 409);
        Assert.Equal("New business name", _w.Store.Rows<CompanyVerificationCase>().Single().ProposedDisplayName);
    }
}
