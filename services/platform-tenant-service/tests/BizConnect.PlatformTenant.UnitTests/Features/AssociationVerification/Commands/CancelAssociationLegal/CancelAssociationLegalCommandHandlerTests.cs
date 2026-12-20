using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.CancelAssociationLegal;

/// <summary>
/// Only a platform administrator may cancel a dossier. Check the decision and the resulting notice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CancelAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Cancel(LegalCase row, long? version = null) =>
        new CancelAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact]
    public async Task RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);

        var result = await Cancel(row);

        Assert.Equal((AssociationVerificationStatus.CANCELLED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.CANCELLED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        await Assert.ThrowsAsync<ForbiddenException>(() => Cancel(row));
    }

    [Fact]
    public async Task MissingVerificationBoundaryThrows()
    {
        _w.Actor.IsSuperAdmin = true;
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new CancelAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(Guid.Empty, new() { Version = 1, Reason = "Missing" }), default));
    }

}
