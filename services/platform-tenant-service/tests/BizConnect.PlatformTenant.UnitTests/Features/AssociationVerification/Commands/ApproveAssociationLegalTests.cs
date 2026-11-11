using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-012-05 Review the association legal dossier
public sealed class ApproveAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Approve(LegalCase row, long? version = null) =>
        new ApproveAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Fact, UnitCase("FN-012-05", "UTCID01", "N", Pre = "Legal dossier SUBMITTED at version 1", Input = "SA approves",
        Return = "Dossier APPROVED, version 2; history and notice recorded", Exception = "None")]
    public async Task FN012_05_UTCID01_RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await Approve(row);

        Assert.Equal((AssociationVerificationStatus.APPROVED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.APPROVED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-05", "UTCID08", "A", Pre = "Legal dossier SUBMITTED at version 1", Input = "SA approves with version 0",
        Return = "No decision or notice", Exception = "ConflictException")]
    public async Task FN012_05_UTCID08_RejectsStaleDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        await Assert.ThrowsAsync<ConflictException>(() => Approve(row, 0));
        Assert.Empty(_w.Store.History);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-012-05", "UTCID02", "N", Pre = "Dossier owns the tenant suspension", Input = "Approve supplementary dossier",
        Return = "Tenant restored and status notice emitted", Exception = "None")]
    public async Task FN012_05_UTCID02_RestoresOnlySuspensionOwnedByThisDossier()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.SuspendedByCase = true;
        _w.Store.Tenant.Suspend(TestData.AccountId, "Overdue legal dossier", TestData.Now.AddDays(-1));

        await Approve(row);

        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
        Assert.False(row.SuspendedByCase);
        Assert.Contains(_w.Store.Outbox, m => m.EventType == "platform.tenant.status_changed.v1");
    }
}
