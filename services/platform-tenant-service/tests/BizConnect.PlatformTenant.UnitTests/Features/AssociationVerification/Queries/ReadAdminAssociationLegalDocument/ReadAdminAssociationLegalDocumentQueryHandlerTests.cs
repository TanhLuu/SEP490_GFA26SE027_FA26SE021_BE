using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Queries.ReadAdminAssociationLegalDocument;

public sealed class ReadAdminAssociationLegalDocumentQueryHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationVerificationFile> Read(Guid file) =>
        new ReadAdminAssociationLegalDocumentQueryHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, file), default);

    [Fact]
    public async Task ReturnsScopedDocumentBytes()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed();

        var file = await _w.Store.SeedDocument(row, _w.Files);
        var result = await Read(file.DocumentId);

        Assert.Equal(TestData.SupportImage, result.Content);
        Assert.Equal("decision.jpg", result.FileName);
        Assert.Equal(("tenant-legal", row.VerificationId, file.ObjectKey), Assert.Single(_w.Files.Reads));
    }
}
