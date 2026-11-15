using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Queries;

// FN-025-02 View and review membership applications
public sealed class GetTenantApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    [Fact, UnitCase("FN-025-02", "UTCID03", "N", Pre = "Application still DRAFT", Input = "AA opens it in the association workspace",
        Return = "Business summary shown without the approved dossier", Exception = "None")]
    public async Task FN025_02_UTCID03_AssociationCannotSeeDossierBeforeSubmission()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);

        var result = await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default);

        Assert.Equal(row.ApplicationId, result.Application.ApplicationId);
        Assert.Null(result.ApprovedBusinessRegistration);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-025-03", "UTCID05", "N", Pre = "Application WITHDRAWN by the company", Input = "AA opens it in the association workspace",
        Return = "Only who asked is shown: no dossier, tax code or contacts", Exception = "None")]
    public async Task FN025_03_UTCID05_AssociationCannotSeeDossierAfterWithdrawal()
    {
        var row = _w.Seed(MembershipApplicationStatus.WITHDRAWN);

        var result = await new GetTenantApplicationQueryHandler(_w.Actions()).Handle(new(TestData.TenantId, row.ApplicationId), default);

        Assert.Null(result.ApprovedBusinessRegistration);
        Assert.Equal((string.Empty, (string?)null, (string?)null, (string?)null), (result.Company.TaxId, result.Company.Email, result.Company.Phone, result.Company.Address));
        Assert.False(string.IsNullOrEmpty(result.Company.LegalName));
    }
}
