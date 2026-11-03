using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands;

// FN-022-01 Create and submit an information change request
public sealed class CreateChangeRequestTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Create(string name = "New business name") =>
        new CreateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new() { Reason = "Update trading identity", DisplayName = name }), default);

    [Fact, UnitCase("FN-022-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_01_UTCID01_CreatesProposalWithoutChangingVerifiedIdentity()
    {
        TestData.ApprovedBusiness(_w.Store);

        var result = await Create();

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, "New business name"), (result.Case.Status, result.Case.ProposedDisplayName));
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Single(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID02", "A", Pre = "Open change request exists", Input = "Valid request",
        Return = "No second case", Exception = "BusinessException:409")]
    public async Task FN022_01_UTCID02_OpenChangeRequestPreventsDuplicate()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "VERIFICATION_CASE_ALREADY_OPEN");
        Assert.Single(_w.Store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID03", "A", Pre = "Valid stored state", Input = "Current display name",
        Return = "No empty proposal", Exception = "BusinessException:400")]
    public async Task FN022_01_UTCID03_UnchangedProposalCannotCreateCase()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Create("Hoa Binh Trading"), "CHANGE_REQUEST_EMPTY");
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
