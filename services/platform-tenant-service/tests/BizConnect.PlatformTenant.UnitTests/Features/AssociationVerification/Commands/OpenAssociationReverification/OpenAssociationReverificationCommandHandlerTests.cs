using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.OpenAssociationReverification;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.OpenAssociationReverification;

/// <summary>
/// Require distinct document types of one group. The deadline is always fourteen days and mandatory
/// evidence always carries enforcement.
/// </summary>
[Trait("Scope", "Core")]
public sealed class OpenAssociationReverificationCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Open(params string[] types) =>
        new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(TestData.TenantId, new() { DocumentTypes = types.Length > 0 ? types : ["ESTABLISHMENT"], Reason = "Please renew legal evidence" }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsRequiredMixedWithOptionalDocuments()
    {
        _w.Actor.IsSuperAdmin = true;
        _w.Catalog.Types = [.. _w.Catalog.Types, new("OPTIONAL", "Optional evidence", null, false)];

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Open("ESTABLISHMENT", "OPTIONAL"));

        Assert.Equal("LEGAL_DOCUMENT_GROUPS_MIXED", error.Code);
        Assert.Empty(_w.Store.Cases);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RequiredDocumentIsAlwaysEnforced()
    {
        _w.Actor.IsSuperAdmin = true;

        var result = await Open();

        Assert.Equal(AssociationVerificationSeverity.SUSPEND, result.Current!.Verification.Severity);
        Assert.Equal(TestData.Now.AddDays(14), result.Current.Verification.DueAt);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DuplicateDocumentTypesAreRejected()
    {
        _w.Actor.IsSuperAdmin = true;

        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            new OpenAssociationReverificationCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog)
                .Handle(new(TestData.TenantId, new() { DocumentTypes = ["ESTABLISHMENT", "ESTABLISHMENT"], Reason = "Please renew legal evidence" }), default));

        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", error.Code);
        Assert.Empty(_w.Store.Cases);
    }
}
