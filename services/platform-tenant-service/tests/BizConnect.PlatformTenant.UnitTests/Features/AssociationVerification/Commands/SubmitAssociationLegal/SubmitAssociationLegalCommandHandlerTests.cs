using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.SubmitAssociationLegal;

public sealed class SubmitAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Submit(LegalCase row) =>
        new SubmitAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, row.Version), default);

    [Fact]
    public async Task SubmitsCompleteChecklistAndNotifiesPlatform()
    {
        var row = _w.Store.Seed();

        await _w.Store.SeedDocument(row, _w.Files);
        var result = await Submit(row);

        Assert.Equal(AssociationVerificationStatus.SUBMITTED, result.Current!.Verification.Status);
        Assert.Equal(TestData.Now, result.Current.Verification.SubmittedAt);
        Assert.Single(_w.Store.History);
        Assert.Single(_w.Store.Outbox);
    }

    [Fact]
    public async Task MissingRequiredTypePreventsSubmission()
    {
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        file.DocumentTypeCode = "OPTIONAL";

        await Assert.ThrowsAsync<ConflictException>(() => Submit(row));
        Assert.Equal(AssociationVerificationStatus.DRAFT, _w.Store.Cases.Single().Status);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task EmptyDossierCannotBeSubmitted()
    {
        var row = _w.Store.Seed();

        var error = await Assert.ThrowsAsync<ConflictException>(() => Submit(row));

        Assert.Equal("LEGAL_DOCUMENTS_REQUIRED", error.Code);
        Assert.Equal(AssociationVerificationStatus.DRAFT, Assert.Single(_w.Store.Cases).Status);
        Assert.Empty(_w.Store.Outbox);
    }
}
