using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.CreateChangeRequest;

public sealed class CreateChangeRequestCommandHandlerTests
{
    private readonly VerificationWorld _w = new();

    private Task<VerificationCaseView> Create(string name = "New business name") =>
        new CreateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, new() { Reason = "Update trading identity", DisplayName = name }), default);

    [Fact]
    public async Task CreatesProposalWithoutChangingVerifiedIdentity()
    {
        TestData.ApprovedBusiness(_w.Store);

        var result = await Create();

        Assert.Equal((VerificationCaseStatus.AWAITING_OWNER, "New business name"), (result.Case.Status, result.Case.ProposedDisplayName));
        Assert.Equal("Hoa Binh Trading", _w.Store.Rows<Company>().Single().DisplayName);
        Assert.Single(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task OpenChangeRequestPreventsDuplicate()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "VERIFICATION_CASE_ALREADY_OPEN");
        Assert.Single(_w.Store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _w.Store.Saves);
    }

    private Task<VerificationCaseView> Propose(ChangeRequestInput input) =>
        new CreateChangeRequestCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.CompanyId, input), default);

    [Fact]
    public async Task ProposalWithoutDifferenceIsRejected()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Create("Hoa Binh Trading"), "CHANGE_REQUEST_EMPTY", 400);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task SuspendedCompanyCannotRequestChanges()
    {
        TestData.ApprovedBusiness(_w.Store);
        _w.Store.Rows<Company>().Single().Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Create(), "COMPANY_NOT_ACTIVE", 409);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }

    [Fact]
    public async Task ReasonShorterThanTenIsRejected()
    {
        TestData.ApprovedBusiness(_w.Store);

        await Expect.Failure(() => Propose(new() { Reason = "Too short", DisplayName = "New business name" }), "CHANGE_REQUEST_REASON_REQUIRED", 400);
        Assert.Empty(_w.Store.Rows<CompanyVerificationCase>());
    }

    [Fact]
    public async Task TaxIdOfAnotherCompanyIsRejected()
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
