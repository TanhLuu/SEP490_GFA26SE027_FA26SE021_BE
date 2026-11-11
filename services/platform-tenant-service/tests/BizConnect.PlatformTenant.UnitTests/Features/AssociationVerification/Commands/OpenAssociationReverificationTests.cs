using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-014-05 Request reverification of the association legal dossier
public sealed class OpenAssociationReverificationTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Open(int days = 14) =>
        new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = days }), default);

    [Fact, UnitCase("FN-014-05", "UTCID04", "B", Pre = "Re-verification deadline is 1–90 days", Input = "SA opens re-verification with DueDays 91",
        Return = "No dossier created", Exception = "ApplicationValidationException")]
    public async Task FN014_05_UTCID04_RejectsDeadlineBeyondNinetyDays()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(91));
        Assert.Empty(_w.Store.Cases);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-014-05", "UTCID03", "A", Pre = "SA opens association re-verification", Input = "Same document type listed twice", Return = "No dossier created",
        Exception = "ApplicationValidationException LEGAL_DOCUMENT_TYPES_INVALID")]
    public async Task FN014_05_UTCID03_DuplicateDocumentTypesAreRejected()
    {
        _w.Actor.IsSuperAdmin = true;

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog)
                .Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT", "ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = 14 }), default));

        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", error.Code);
        Assert.Empty(_w.Store.Cases);
    }
}
