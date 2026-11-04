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

    private Task<VerificationCaseView> Propose(ChangeRequestInput input) =>
        new CreateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, input), default);

    [Fact, UnitCase("FN-022-01", "UTCID08", "A", Pre = "Approved active company", Input = "Display name equal to the current one",
        Return = "No case", Exception = "BusinessException:400 CHANGE_REQUEST_EMPTY")]
    public async Task FN022_01_UTCID08_ProposalWithoutDifferenceIsRejected()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Create("Hoa Binh Trading"), "CHANGE_REQUEST_EMPTY", 400);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-022-01", "UTCID09", "A", Pre = "Company is SUSPENDED", Input = "Valid change request",
        Return = "No case", Exception = "BusinessException:409 COMPANY_NOT_ACTIVE")]
    public async Task FN022_01_UTCID09_SuspendedCompanyCannotRequestChanges()
    {
        TestData.ApprovedBusiness(_w.Store);
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Create(), "COMPANY_NOT_ACTIVE", 409);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-01", "UTCID10", "A", Pre = "Caller owns a different company", Input = "Change request for this company",
        Return = "No case", Exception = "BusinessException:403 COMPANY_OWNER_REQUIRED")]
    public async Task FN022_01_UTCID10_OnlyOwnerRequestsChanges()
    {
        TestData.ApprovedBusiness(_w.Store);
        _w.Actor.Company = Guid.NewGuid();

        await Expect.Failure(() => Create(), "COMPANY_OWNER_REQUIRED", 403);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-01", "UTCID11", "B", Pre = "Approved active company", Input = "Reason of 9 characters (min 10)",
        Return = "No case", Exception = "BusinessException:400 CHANGE_REQUEST_REASON_REQUIRED")]
    public async Task FN022_01_UTCID11_ReasonShorterThanTenIsRejected()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Propose(new() { Reason = "Too short", DisplayName = "New business name" }), "CHANGE_REQUEST_REASON_REQUIRED", 400);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }

    [Fact, UnitCase("FN-022-01", "UTCID12", "A", Pre = "Tax id 0987654321 belongs to another company", Input = "Propose that tax id",
        Return = "No case", Exception = "BusinessException:409 COMPANY_TAX_ID_IN_USE")]
    public async Task FN022_01_UTCID12_TaxIdOfAnotherCompanyIsRejected()
    {
        TestData.ApprovedBusiness(_w.Store);
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        other.TaxId = "0987654321";
        _w.Store.Seed(other);

        await Expect.Failure(() => Propose(new() { Reason = "Corrected tax registration", TaxId = "0987654321" }), "COMPANY_TAX_ID_IN_USE", 409);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }
}
