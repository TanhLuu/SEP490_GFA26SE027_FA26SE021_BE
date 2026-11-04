using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands;

// FN-014-05 Request reverification of the legal dossier
public sealed class SuspendOverdueAssociationLegalTests
{
    private readonly AssociationVerificationWorld _w = new();
    private LegalCase Overdue() { var row=_w.Store.Seed(AssociationVerificationStatus.DRAFT,AssociationVerificationKind.REVERIFICATION); row.DueAt=TestData.Now; row.Severity=AssociationVerificationSeverity.SUSPEND; return row; }

    private Task<AssociationLegalView> Suspend(LegalCase row) =>
        new SuspendOverdueAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = row.Version }), default);

    [Fact, UnitCase("FN-014-05", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN014_05_UTCID06_SuspendsOverdueAssociationOnce()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = Overdue();

        await Suspend(row);

        Assert.Equal(TenantStatus.SUSPENDED, _w.Store.Tenant.Status);
        Assert.True(row.SuspendedByCase);
        Assert.Equal("platform.tenant.status_changed.v1", Assert.Single(_w.Store.Outbox).EventType);
    }

    [Fact, UnitCase("FN-014-05", "UTCID07", "B", Pre = "Deadline tomorrow", Input = "Valid request",
        Return = "Tenant remains active", Exception = "ConflictException")]
    public async Task FN014_05_UTCID07_DeadlineNotReachedCannotSuspend()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = Overdue();
        row.DueAt = TestData.Now.AddDays(1);

        await Assert.ThrowsAsync<ConflictException>(() => Suspend(row));
        Assert.Equal(TenantStatus.ACTIVE, _w.Store.Tenant.Status);
        Assert.Empty(_w.Store.Outbox);
        Assert.Equal(0, _w.Store.Saves);
    }
}
