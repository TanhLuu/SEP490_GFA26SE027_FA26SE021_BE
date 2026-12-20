using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;

namespace BizConnect.PlatformTenant.UnitTests.Features.AssociationVerification.Commands.SuspendOverdueAssociationLegal;

/// <summary>
/// Suspend an overdue association only once and reject unauthorized attempts.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SuspendOverdueAssociationLegalCommandHandlerTests
{
    private readonly AssociationVerificationWorld _w = new();
    private LegalCase Overdue() { var row=_w.Store.Seed(AssociationVerificationStatus.DRAFT,AssociationVerificationKind.REVERIFICATION); row.DueAt=TestData.Now; row.Severity=AssociationVerificationSeverity.SUSPEND; return row; }

    private Task<AssociationLegalView> Suspend(LegalCase row) =>
        new SuspendOverdueAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(row.VerificationId, new() { Version = row.Version }), default);

    [Fact]
    public async Task SuspendsOverdueAssociationOnce()
    {
        _w.Actor.IsSuperAdmin = true;
        var row = Overdue();

        await Suspend(row);

        Assert.Equal(TenantStatus.SUSPENDED, _w.Store.Tenant.Status);
        Assert.True(row.SuspendedByCase);
        Assert.Equal("platform.tenant.status_changed.v1", Assert.Single(_w.Store.Outbox).EventType);
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        var row = Overdue();
        await Assert.ThrowsAsync<ForbiddenException>(() => Suspend(row));
    }

    [Fact]
    public async Task MissingVerificationBoundaryThrows()
    {
        _w.Actor.IsSuperAdmin = true;
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new SuspendOverdueAssociationLegalCommandHandler(_w.Store, _w.Store, _w.Store, _w.Actor, _w.Access(), _w.Clock, _w.Files, _w.Catalog).Handle(new(Guid.Empty, new() { Version = 1 }), default));
    }

}
