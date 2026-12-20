using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.ApproveAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.ApproveAssociationLegal;

/// <summary>
/// A stale approval must not restore access. Only the dossier that caused a suspension may lift it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ApproveAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();

    private Task<AssociationLegalView> Approve(LegalCase row, long? version = null) =>
        new ApproveAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = version ?? row.Version, Reason = "Decision after legal review" }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecordsDecisionAndNotification()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        var result = await Approve(row);

        Assert.Equal((AssociationVerificationStatus.APPROVED, 2L), (result.Current!.Verification.Status, result.Current.Verification.Version));
        Assert.Equal(AssociationVerificationStatus.APPROVED, Assert.Single(_w.Store.History).ToStatus);
        Assert.Equal(AssociationVerificationRules.NoticeEvent, Assert.Single(_w.Store.Outbox).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsStaleDecision()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED);

        await Assert.ThrowsAsync<ConflictException>(() => Approve(row, 0));
        Assert.Empty(_w.Store.History);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RestoresOnlySuspensionOwnedByThisDossier()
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
