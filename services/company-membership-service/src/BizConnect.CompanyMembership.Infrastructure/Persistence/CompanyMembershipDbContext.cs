using BizConnect.Protection;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;
public class CompanyMembershipDbContext : DbContext
{
    /// <summary>Platform-wide tables: one company profile for every association, the reference catalogues, the
    /// platform-default AI policy and the integration messages. They always live in <c>public</c> and are
    /// schema-qualified, so an association session (search_path = its own schema) still reaches them. Every other table
    /// belongs to an association and exists only in association schemas.</summary>
    public static readonly Type[] SharedEntities = [typeof(Company), typeof(CompanyIndustry), typeof(Industry), typeof(BusinessRegistration), typeof(BusinessRegistrationDocument), typeof(BusinessRegistrationHistory), typeof(RegistrationDocumentType), typeof(CompanyVerificationCase), typeof(CompanyVerificationDocument), typeof(CompanyVerificationHistory), typeof(CompanyProfileChange), typeof(AssociationAiPolicy), typeof(InboxMessage), typeof(OutboxMessage), typeof(AdminActivity)];
    public CompanyMembershipDbContext(DbContextOptions<CompanyMembershipDbContext> options) : base(options)
    {
    }

    protected CompanyMembershipDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<RegistrationDocumentType> RegistrationDocumentTypes => Set<RegistrationDocumentType>();
    public DbSet<Industry> Industries => Set<Industry>();
    public DbSet<CompanyIndustry> CompanyIndustrys => Set<CompanyIndustry>();
    public DbSet<BusinessRegistration> BusinessRegistrations => Set<BusinessRegistration>();
    public DbSet<BusinessRegistrationDocument> BusinessRegistrationDocuments => Set<BusinessRegistrationDocument>();
    public DbSet<BusinessRegistrationHistory> BusinessRegistrationHistories => Set<BusinessRegistrationHistory>();
    public DbSet<CompanyVerificationCase> CompanyVerificationCases => Set<CompanyVerificationCase>();
    public DbSet<CompanyVerificationDocument> CompanyVerificationDocuments => Set<CompanyVerificationDocument>();
    public DbSet<CompanyVerificationHistory> CompanyVerificationHistories => Set<CompanyVerificationHistory>();
    public DbSet<CompanyProfileChange> CompanyProfileChanges => Set<CompanyProfileChange>();
    public DbSet<MembershipPackageVersion> MembershipPackageVersions => Set<MembershipPackageVersion>();
    public DbSet<MembershipPackageSubscription> MembershipPackageSubscriptions => Set<MembershipPackageSubscription>();
    public DbSet<MembershipPackage> MembershipPackages => Set<MembershipPackage>();
    public DbSet<MembershipApplication> MembershipApplications => Set<MembershipApplication>();
    public DbSet<MembershipInvitation> MembershipInvitations => Set<MembershipInvitation>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<MembershipAllowanceUsage> MembershipAllowanceUsages => Set<MembershipAllowanceUsage>();
    public DbSet<AssociationKnowledgeDocument> AssociationKnowledgeDocuments => Set<AssociationKnowledgeDocument>();
    public DbSet<MembershipReminderPolicy> MembershipReminderPolicies => Set<MembershipReminderPolicy>();
    public DbSet<AssociationAiPolicy> AssociationAiPolicies => Set<AssociationAiPolicy>();
    public DbSet<MembershipHistory> MembershipHistories => Set<MembershipHistory>();
    public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<MembershipPackagePromotion> MembershipPackagePromotions => Set<MembershipPackagePromotion>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UsePersonalDataIndexes();
    [DbFunction("translate", IsBuiltIn = true)]
    public static string Translate(string text, string from, string to) =>
        throw new NotSupportedException("For PostgreSQL queries only.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CompanyMembershipDbContext).Assembly);
        foreach (var type in SharedEntities)
        {
            var entity = modelBuilder.Entity(type);
            entity.ToTable(entity.Metadata.GetTableName()!, "public");
        }

        BizConnect.Persistence.EnumCheckConstraints.Apply(modelBuilder);
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()))
            entity.SetIsTableExcludedFromMigrations(!MigratesHere(entity.ClrType));
    }

    /// <summary>Tables this context's migrations create: the public chain owns the platform-wide tables.</summary>
    protected virtual bool MigratesHere(Type entity) => SharedEntities.Contains(entity);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AdvanceVersions()
    {
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries<IVersionedEntity>().Where(entry => entry.State == EntityState.Modified))
        {
            // The original version stays in the UPDATE predicate; database conflicts reject stale writes.
            var version = entry.Property(entity => entity.Version);
            version.CurrentValue = checked(version.OriginalValue + 1);
            version.IsModified = true;
        }
    }
}

/// <summary>Builds and upgrades an association schema: the same model, with the platform-wide tables excluded from its
/// migrations (they stay in public and association tables reference them there). Never used to serve requests.</summary>
public sealed class CompanyMembershipAssociationDbContext(DbContextOptions<CompanyMembershipAssociationDbContext> options) : CompanyMembershipDbContext(options)
{
    protected override bool MigratesHere(Type entity) => !SharedEntities.Contains(entity);
}
