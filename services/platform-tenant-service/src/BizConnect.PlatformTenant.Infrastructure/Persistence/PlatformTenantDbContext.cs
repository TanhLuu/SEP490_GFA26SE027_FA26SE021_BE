using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence;

public sealed class PlatformTenantDbContext(DbContextOptions<PlatformTenantDbContext> options) : DbContext(options)
{
    public DbSet<PlatformPlan> PlatformPlans => Set<PlatformPlan>();

    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();

    public DbSet<FeatureDefinition> FeatureDefinitions => Set<FeatureDefinition>();

    public DbSet<PlanVersionFeature> PlanVersionFeatures => Set<PlanVersionFeature>();

    public DbSet<QuotaDefinition> QuotaDefinitions => Set<QuotaDefinition>();

    public DbSet<PlanVersionQuota> PlanVersionQuotas => Set<PlanVersionQuota>();

    public DbSet<AssociationRegistration> AssociationRegistrations =>
        Set<AssociationRegistration>();

    public DbSet<AssociationRegistrationDocument> AssociationRegistrationDocuments =>
        Set<AssociationRegistrationDocument>();

    public DbSet<AssociationRegistrationInformationRequest> AssociationRegistrationInformationRequests =>
        Set<AssociationRegistrationInformationRequest>();

    public DbSet<AssociationRegistrationHistory> AssociationRegistrationHistory =>
        Set<AssociationRegistrationHistory>();

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantProfile> TenantProfiles => Set<TenantProfile>();

    public DbSet<TenantBranding> TenantBranding => Set<TenantBranding>();

    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();

    public DbSet<TenantStatusHistory> TenantStatusHistory => Set<TenantStatusHistory>();

    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();

    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<TenantFeatureOverride> TenantFeatureOverrides => Set<TenantFeatureOverride>();

    public DbSet<TenantQuotaOverride> TenantQuotaOverrides => Set<TenantQuotaOverride>();

    public DbSet<TenantUsageSnapshot> TenantUsageSnapshots => Set<TenantUsageSnapshot>();

    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();

    public DbSet<SupportAccessGrant> SupportAccessGrants => Set<SupportAccessGrant>();

    public DbSet<TenantExportPackage> TenantExportPackages => Set<TenantExportPackage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        if (Database.IsNpgsql()) modelBuilder.HasSequence<long>("platform_ai_entitlement_revision_seq");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformTenantDbContext).Assembly);
    }
}

