using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.OpenAssociationReverification;

/// <summary>
/// Require distinct document types and a deadline of one to fourteen days. Mandatory evidence always
/// carries enforcement.
/// </summary>
[Trait("Scope", "Core")]
public sealed class OpenAssociationReverificationCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Open(int days = 14) =>
        new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = days }), default);

    [Fact]
    public async Task RejectsDeadlineBeyondFourteenDays()
    {
        _w.Actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(15));
        Assert.Empty(_w.Store.Cases);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task RequiredDocumentIsAlwaysEnforced()
    {
        _w.Actor.IsSuperAdmin = true;

        var result = await Open();

        Assert.Equal(AssociationVerificationSeverity.SUSPEND, result.Current!.Verification.Severity);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task DuplicateDocumentTypesAreRejected()
    {
        _w.Actor.IsSuperAdmin = true;

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog)
                .Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT", "ESTABLISHMENT"], Reason = "Please renew legal evidence", DueDays = 14 }), default));

        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", error.Code);
        Assert.Empty(_w.Store.Cases);
    }

    [Fact]
    public async Task ZeroDaysBoundaryIsRejected()
    {
        _w.Actor.IsSuperAdmin = true;
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(0));
    }
}
