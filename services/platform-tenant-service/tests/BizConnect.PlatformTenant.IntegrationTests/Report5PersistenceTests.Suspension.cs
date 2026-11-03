using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;
public sealed partial class Report5PersistenceTests
{
    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Manual_platform_decisions_release_legal_case_ownership_atomically()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Guid.NewGuid();
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "CLN_" + Guid.NewGuid().ToString("N"), "Cleanup association", actor, now.AddDays(-3));
        tenant.StartProvisioning(now.AddDays(-2));
        tenant.Activate(now.AddDays(-2));
        tenant.Suspend(actor, "Original legal suspension", now.AddDays(-1));
        var dossier = new AssociationVerification
        {
            VerificationId = Guid.NewGuid(),
            TenantId = tenant.TenantId,
            Kind = AssociationVerificationKind.REVERIFICATION,
            Status = AssociationVerificationStatus.DRAFT,
            RequestedDocumentTypes = ["LICENSE"],
            Severity = AssociationVerificationSeverity.SUSPEND,
            DueAt = now.AddDays(-1),
            SuspendedByCase = true,
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddDays(-1),
        };
        await using (var seed = fixture.Open())
        {
            seed.AddRange(tenant, dossier);
            await seed.SaveChangesAsync();
        }

        await using (var db = fixture.Open())
        {
            var restored = await ChangeSuspensionAsync(db, tenant.TenantId, actor, false, new TenantSuspensionRequest { Version = tenant.Version, Reason = "Manual restoration" }, now, default);
            var current = await db.AssociationVerifications.AsNoTracking().SingleAsync(item => item.VerificationId == dossier.VerificationId);
            Assert.False(current.SuspendedByCase);
            Assert.Equal(dossier.Version + 1, current.Version);
            await ChangeSuspensionAsync(db, tenant.TenantId, actor, true, new TenantSuspensionRequest { Version = restored.Version, Reason = "Quá hạn bổ sung hồ sơ pháp lý theo quyết định thủ công" }, now.AddMinutes(1), default);
        }

        await using var read = fixture.Open();
        var persisted = await read.Tenants.SingleAsync(item => item.TenantId == tenant.TenantId);
        var legal = await read.AssociationVerifications.SingleAsync(item => item.VerificationId == dossier.VerificationId);
        Assert.False(legal.RestoreOwnedSuspension(persisted, actor, "Approved", now.AddMinutes(2)));
        Assert.Equal(TenantStatus.SUSPENDED, persisted.Status);
    }

    private static Task<TenantLifecycleResponse> ChangeSuspensionAsync(PlatformTenantDbContext db, Guid tenantId, Guid actor, bool suspend, TenantSuspensionRequest request, DateTimeOffset now, CancellationToken ct)
    {
        var store = new TenantOperationsStore(db);
        return new TenantOperationsChangeSuspensionCommandHandler(store, store, new SuspensionAccount(actor), new SuspensionClock(now)).Handle(new(tenantId, suspend, request), ct);
    }

    private sealed class SuspensionClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class SuspensionAccount(Guid actor) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId => actor;
        public Guid? TenantId => null;
        public IReadOnlyCollection<string> Roles => ["SUPER_ADMIN"];
        public IReadOnlyCollection<string> Permissions => [];
        public bool IsSuperAdmin => true;

        public bool HasPermission(string permission) => true;
    }
}
