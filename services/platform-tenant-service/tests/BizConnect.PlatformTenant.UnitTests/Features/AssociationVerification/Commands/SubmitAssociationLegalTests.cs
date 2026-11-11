using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-04 Submit and track the association legal dossier
public sealed class SubmitAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Submit(LegalCase row) =>
        new SubmitAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, row.Version), default);

    [Fact, UnitCase("FN-012-04", "UTCID03", "N", Pre = "Draft dossier with every required document", Input = "AA submits the dossier",
        Return = "Dossier SUBMITTED at the current time; SA notified", Exception = "None")]
    public async Task FN012_04_UTCID03_SubmitsCompleteChecklistAndNotifiesPlatform()
    {
        var row = _w.Store.Seed();

        await _w.Store.SeedDocument(row, _w.Files);
        var result = await Submit(row);

        Assert.Equal(AssociationVerificationStatus.SUBMITTED, result.Current!.Verification.Status);
        Assert.Equal(TestData.Now, result.Current.Verification.SubmittedAt);
        Assert.Single(_w.Store.History);
        Assert.Single(_w.Store.Outbox);
    }

    [Fact, UnitCase("FN-012-04", "UTCID10", "A", Pre = "Draft dossier with only an optional document", Input = "AA submits the dossier",
        Return = "Dossier stays DRAFT; no notice", Exception = "ConflictException")]
    public async Task FN012_04_UTCID10_MissingRequiredTypePreventsSubmission()
    {
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        file.DocumentTypeCode = "OPTIONAL";

        await Assert.ThrowsAsync<ConflictException>(() => Submit(row));
        Assert.Equal(AssociationVerificationStatus.DRAFT, _w.Store.Cases.Single().Status);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-04", "UTCID12", "A", Pre = "Draft dossier with no uploaded document", Input = "Submit dossier",
        Return = "Dossier stays DRAFT; no notice", Exception = "ConflictException LEGAL_DOCUMENTS_REQUIRED")]
    public async Task FN012_04_UTCID12_EmptyDossierCannotBeSubmitted()
    {
        var row = _w.Store.Seed();

        var error = await Assert.ThrowsAsync<ConflictException>(() => Submit(row));

        Assert.Equal("LEGAL_DOCUMENTS_REQUIRED", error.Code);
        Assert.Equal(AssociationVerificationStatus.DRAFT, Assert.Single(_w.Store.Cases).Status);
        Assert.Empty(_w.Store.Outbox);
    }
}
