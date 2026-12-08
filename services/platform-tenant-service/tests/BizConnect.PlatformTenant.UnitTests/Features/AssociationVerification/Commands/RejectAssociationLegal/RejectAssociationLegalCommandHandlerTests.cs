using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.RejectAssociationLegal;

public sealed class RejectAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Reject(LegalCase row, long? version = null) =>
        new RejectAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact]
    public async Task RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await Reject(row);

        Assert.Equal((AssociationVerificationStatus.REJECTED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.REJECTED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);
        await Assert.ThrowsAsync<ForbiddenException>(() => Reject(row));
    }

    [Fact]
    public async Task MissingVerificationBoundaryThrows()
    {
        _w.Actor.IsSuperAdmin = true;
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new RejectAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(Guid.Empty, new() { Version = 1, Reason = "Missing" }), default));
    }

}
