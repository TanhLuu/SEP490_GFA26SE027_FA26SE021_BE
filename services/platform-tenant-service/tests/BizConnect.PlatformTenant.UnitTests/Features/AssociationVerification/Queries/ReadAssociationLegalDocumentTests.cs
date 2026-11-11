using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAssociationLegalDocument;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries;

// FN-012-04 Submit and track the association legal dossier
public sealed class ReadAssociationLegalDocumentTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationVerificationFile> Read(Guid file) =>
        new ReadAssociationLegalDocumentQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, file), default);

    [Fact, UnitCase("FN-012-04", "UTCID07", "N", Pre = "Dossier with document decision.jpg", Input = "AA downloads it",
        Return = "File bytes and name returned from the dossier's storage scope", Exception = "None")]
    public async Task FN012_04_UTCID07_ReturnsScopedDocumentBytes()
    {
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        var result = await Read(file.DocumentId);

        Assert.Equal(TestData.SupportImage, result.Content);
        Assert.Equal("decision.jpg", result.FileName);
        Assert.Equal(("tenant-legal", row.VerificationId, file.ObjectKey), Assert.Single(_w.Files.Reads));
    }
}
