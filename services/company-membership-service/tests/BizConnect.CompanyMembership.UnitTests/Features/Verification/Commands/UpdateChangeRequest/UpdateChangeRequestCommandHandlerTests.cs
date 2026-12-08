using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.UpdateChangeRequest;

public sealed class UpdateChangeRequestCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Update(CompanyVerificationCase row, long version = 2) =>
        new UpdateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = version, Reason = "Updated trading identity", DisplayName = "Revised business name" }), default);

    [Fact]
    public async Task ReplacesEditableProposalAndAdvancesVersion()
    {
        var row = _w.Seed();

        var result = await Update(row);

        Assert.Equal(("Revised business name", 3L), (result.Case.ProposedDisplayName, result.Case.Version));
        Assert.Equal("Hoa Binh Trading", result.Current.DisplayName);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task MissingCaseThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new UpdateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, Guid.NewGuid(), new() { Version = 1, Reason = "Updated trading identity", DisplayName = "Revised business name" }), default));
    }

    [Fact]
    public async Task StaleVersionBoundaryThrows()
    {
        var row = _w.Seed();
        await Assert.ThrowsAnyAsync<Exception>(() => Update(row, version: 0));
    }

}
