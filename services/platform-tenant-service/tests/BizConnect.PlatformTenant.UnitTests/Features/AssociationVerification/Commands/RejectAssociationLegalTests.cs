using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-05 Review the association legal dossier
public sealed class RejectAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Reject(LegalCase row, long? version = null) =>
        new RejectAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact, UnitCase("FN-012-05", "UTCID04", "N", Pre = "Legal dossier SUBMITTED", Input = "SA rejects",
        Return = "Dossier REJECTED, version 2; history and notice recorded", Exception = "None")]
    public async Task FN012_05_UTCID04_RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await Reject(row);

        Assert.Equal((AssociationVerificationStatus.REJECTED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.REJECTED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

}
