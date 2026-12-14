using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence;
public sealed class PlatformTenantDbContext(DbContextOptions<PlatformTenantDbContext> options, ICurrentAccount? currentAccount = null) : DbContext(options)
{
    private void CaptureOriginatingIp()
    {
        if (currentAccount?.IsAuthenticated != true || currentAccount.AccountId is not { } actor)
            return;
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries<TenantStatusHistory>().Where(entry => entry.State == EntityState.Added && entry.Entity.ChangedByAccountId == actor))
            entry.Entity.CaptureIpAddress(currentAccount.IpAddress);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CaptureOriginatingIp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CaptureOriginatingIp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public DbSet<PlatformPlan> PlatformPlans => Set<PlatformPlan>();
    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();
    public DbSet<FeatureDefinition> FeatureDefinitions => Set<FeatureDefinition>();
    public DbSet<PlanVersionFeature> PlanVersionFeatures => Set<PlanVersionFeature>();
    public DbSet<QuotaDefinition> QuotaDefinitions => Set<QuotaDefinition>();
    public DbSet<PlanVersionQuota> PlanVersionQuotas => Set<PlanVersionQuota>();
    public DbSet<AssociationRegistration> AssociationRegistrations => Set<AssociationRegistration>();
    public DbSet<AssociationRegistrationHistory> AssociationRegistrationHistory => Set<AssociationRegistrationHistory>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantProfile> TenantProfiles => Set<TenantProfile>();
    public DbSet<TenantChangeRequest> TenantChangeRequests => Set<TenantChangeRequest>();
    public DbSet<TenantChangeAttachment> TenantChangeAttachments => Set<TenantChangeAttachment>();
    public DbSet<AssociationVerification> AssociationVerifications => Set<AssociationVerification>();
    public DbSet<AssociationVerificationDocument> AssociationVerificationDocuments => Set<AssociationVerificationDocument>();
    public DbSet<AssociationVerificationHistory> AssociationVerificationHistory => Set<AssociationVerificationHistory>();
    public DbSet<TenantProfileChange> TenantProfileChanges => Set<TenantProfileChange>();
    public DbSet<TenantBranding> TenantBranding => Set<TenantBranding>();
    public DbSet<TenantLandingSettings> TenantLandingSettings => Set<TenantLandingSettings>();
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();
    public DbSet<TenantStatusHistory> TenantStatusHistory => Set<TenantStatusHistory>();
    public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<SupportAttachment> SupportAttachments => Set<SupportAttachment>();

    // Keeps the tax ID blind index in step with the encrypted value on every save.
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => BizConnect.Protection.PersonalData.UsePersonalDataIndexes(optionsBuilder);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        if (Database.IsNpgsql())
            modelBuilder.HasSequence<long>("platform_ai_entitlement_revision_seq");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlatformTenantDbContext).Assembly);
        BizConnect.Persistence.EnumCheckConstraints.Apply(modelBuilder);
    }
}
