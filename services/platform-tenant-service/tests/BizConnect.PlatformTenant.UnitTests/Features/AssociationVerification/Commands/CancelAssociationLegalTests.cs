using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.CancelAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-05 Review the association legal dossier
public sealed class CancelAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Cancel(LegalCase row, long? version = null) =>
        new CancelAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact, UnitCase("FN-012-05", "UTCID03", "N", Pre = "Re-verification dossier SUBMITTED", Input = "SA cancels it",
        Return = "Dossier CANCELLED, version 2; history and notice recorded", Exception = "None")]
    public async Task FN012_05_UTCID03_RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);

        var result = await Cancel(row);

        Assert.Equal((AssociationVerificationStatus.CANCELLED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.CANCELLED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

}
