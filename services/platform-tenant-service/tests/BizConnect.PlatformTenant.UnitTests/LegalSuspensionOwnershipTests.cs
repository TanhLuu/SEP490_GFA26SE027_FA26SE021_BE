using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;
public sealed class LegalSuspensionOwnershipTests
{
    [Fact, Trait("Category", "CleanupRegression")]
    public void Owned_suspension_restores_without_parsing_the_display_reason()
    {
        var tenant = Seed.ActiveTenant();
        var actor = Guid.NewGuid();
        tenant.Suspend(actor, "A revised or translated display reason", FixedClock.T0);
        var dossier = new AssociationVerification
        {
            TenantId = tenant.TenantId,
            SuspendedByCase = true
        };
        Assert.True(dossier.RestoreOwnedSuspension(tenant, actor, "Approved", FixedClock.T0.AddDays(1)));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
        Assert.False(dossier.SuspendedByCase);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public void Manual_suspension_is_preserved_even_when_its_text_matches_the_old_prefix()
    {
        var tenant = Seed.ActiveTenant();
        var actor = Guid.NewGuid();
        tenant.Suspend(actor, "Quá hạn bổ sung hồ sơ pháp lý theo quyết định thủ công", FixedClock.T0);
        var dossier = new AssociationVerification
        {
            TenantId = tenant.TenantId,
            SuspendedByCase = false
        };
        Assert.False(dossier.RestoreOwnedSuspension(tenant, actor, "Approved", FixedClock.T0.AddDays(1)));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public void Another_associations_suspension_cannot_be_restored()
    {
        var tenant = Seed.ActiveTenant();
        var actor = Guid.NewGuid();
        tenant.Suspend(actor, "Suspended", FixedClock.T0);
        var dossier = new AssociationVerification
        {
            TenantId = Guid.NewGuid(),
            SuspendedByCase = true
        };
        Assert.False(dossier.RestoreOwnedSuspension(tenant, actor, "Approved", FixedClock.T0.AddDays(1)));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }
}
