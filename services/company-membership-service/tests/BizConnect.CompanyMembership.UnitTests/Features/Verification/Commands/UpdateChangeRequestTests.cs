using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class UpdateChangeRequestTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Update(CompanyVerificationCase row, long version = 2) =>
        new UpdateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = version, Reason = "Updated trading identity", DisplayName = "Revised business name" }), default);

    [Fact, UnitCase("FN-022-03", "UTCID03", "N", Pre = "Own editable change request at version 2", Input = "Change proposed name to 'Revised business name'",
        Return = "Proposal replaced, version 3; current values unchanged", Exception = "None")]
    public async Task FN022_03_UTCID03_ReplacesEditableProposalAndAdvancesVersion()
    {
        var row = _w.Seed();

        var result = await Update(row);

        Assert.Equal(("Revised business name", 3L), (result.Case.ProposedDisplayName, result.Case.Version));
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Equal(1, _w.Store.Saves);
    }

}
