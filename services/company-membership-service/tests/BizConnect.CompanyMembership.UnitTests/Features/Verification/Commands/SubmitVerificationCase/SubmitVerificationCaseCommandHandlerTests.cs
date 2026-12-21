using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.SubmitVerificationCase;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Commands.SubmitVerificationCase;

/// <summary>
/// Only an awaiting-owner case can be submitted. Identity changes require evidence, requested documents must be present and a returned case must be supplemented.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SubmitVerificationCaseCommandHandlerTests
{
    private readonly VerificationWorld _w = new() { Actor = { SuperAdmin = false } };

    private Task<VerificationCaseView> Submit(CompanyVerificationCase row) =>
        new SubmitVerificationCaseCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, new FakeRegistrations(_w.Store)).Handle(new(TestData.CompanyId, row.CaseId, new() { Version = row.Version }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task LegalIdentityChangeNeedsEvidence()
    {
        var row = _w.Seed();
        row.ProposedLegalName = "New legal trading company";

        await Expect.Failure(() => Submit(row), "LEGAL_CHANGE_DOCUMENT_REQUIRED");
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, _w.Store.Rows<CompanyVerificationCase>().Single().Status);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonDraftCaseCannotBeSubmitted()
    {
        var k = _w.Seed(VerificationCaseStatus.APPROVED);
        await Expect.Failure(() => Submit(k), "INVALID_VERIFICATION_TRANSITION");
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SubmittingAChangeRequestMovesItToReview()
    {
        var row = _w.Seed();

        var result = await Submit(row);

        Assert.Equal(VerificationCaseStatus.SUBMITTED, result.Case.Status);
        Assert.Equal(TestData.Now, result.Case.SubmittedAt);
        Assert.Single(_w.Store.Rows<CompanyVerificationHistory>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OwnerOfAnotherCompanyIsRejectedBeforeAnyWrite()
    {
        var row = _w.Seed();
        _w.Actor.Company = Guid.NewGuid();

        await Expect.Failure(() => Submit(row), "COMPANY_OWNER_REQUIRED", 403);

        Assert.Equal(0, _w.Store.Saves);
        Assert.Empty(_w.Store.Rows<CompanyVerificationHistory>());
    }
}
