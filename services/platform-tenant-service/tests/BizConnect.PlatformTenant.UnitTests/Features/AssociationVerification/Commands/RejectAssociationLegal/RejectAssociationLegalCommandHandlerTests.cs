using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.RejectAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.RejectAssociationLegal;

/// <summary>
/// Enforced rejection opens a single remediation request. A manual suspension stays under administrator
/// control.
/// </summary>
[Trait("Scope", "Core")]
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
    public async Task RejectingAReminderOnlyClosesIt()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.Severity = AssociationVerificationSeverity.NOTICE;

        await Reject(row);

        Assert.Equal(AssociationVerificationStatus.REJECTED, Assert.Single(_w.Store.Cases).Status);
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
    }

    [Fact]
    public async Task RejectingAnEnforcedRequestSuspendsAndOpensOneRemediationRequest()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.Severity = AssociationVerificationSeverity.SUSPEND;

        var result = await Reject(row);

        var next = Assert.Single(_w.Store.Cases, x => x.Status == AssociationVerificationStatus.DRAFT);
        Assert.Equal(AssociationVerificationStatus.REJECTED, row.Status);
        Assert.Equal((AssociationVerificationSeverity.SUSPEND, true, TestData.Now.AddDays(14)), (next.Severity, next.SuspendedByCase, next.DueAt!.Value));
        Assert.Equal(["ESTABLISHMENT"], next.RequestedDocumentTypes);
        Assert.Equal(TenantStatus.SUSPENDED, _w.Store.Tenant.Status);
        Assert.Equal(next.VerificationId, result.Current!.Verification.VerificationId);
    }

    [Fact]
    public async Task AReasonAtTheLimitIsKeptWhole()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.Severity = AssociationVerificationSeverity.SUSPEND;
        var reason = new string('r', 1000);

        await new RejectAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog)
            .Handle(new(row.VerificationId, new() { Version = row.Version, Reason = reason }), default);

        var next = Assert.Single(_w.Store.Cases, x => x.Status == AssociationVerificationStatus.DRAFT);
        Assert.Equal(reason, Assert.Single(_w.Store.History, x => x.VerificationId == next.VerificationId).Reason);
    }

    [Fact]
    public async Task RejectingNeverTakesOverAManualSuspension()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = _w.Store.Seed(AssociationVerificationStatus.SUBMITTED, AssociationVerificationKind.REVERIFICATION);
        row.Severity = AssociationVerificationSeverity.SUSPEND;
        _w.Store.Tenant.Status = TenantStatus.SUSPENDED;

        await Reject(row);

        Assert.False(Assert.Single(_w.Store.Cases, x => x.Status == AssociationVerificationStatus.DRAFT).SuspendedByCase);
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
