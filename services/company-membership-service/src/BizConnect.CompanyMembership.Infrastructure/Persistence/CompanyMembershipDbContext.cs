using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

public sealed class CompanyMembershipDbContext(DbContextOptions<CompanyMembershipDbContext> options) : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyContact> CompanyContacts => Set<CompanyContact>();
    public DbSet<CompanyRepresentative> CompanyRepresentatives => Set<CompanyRepresentative>();
    public DbSet<Industry> Industries => Set<Industry>();
    public DbSet<CompanyIndustry> CompanyIndustrys => Set<CompanyIndustry>();
    public DbSet<ProductService> ProductServices => Set<ProductService>();
    public DbSet<CompanyCapability> CompanyCapabilities => Set<CompanyCapability>();
    public DbSet<CompanyMarket> CompanyMarkets => Set<CompanyMarket>();
    public DbSet<CompanyVisibilityPolicy> CompanyVisibilityPolicies => Set<CompanyVisibilityPolicy>();
    public DbSet<BusinessRegistration> BusinessRegistrations => Set<BusinessRegistration>();
    public DbSet<BusinessRegistrationDocument> BusinessRegistrationDocuments => Set<BusinessRegistrationDocument>();
    public DbSet<BusinessRegistrationHistory> BusinessRegistrationHistories => Set<BusinessRegistrationHistory>();
    public DbSet<MembershipPackageVersion> MembershipPackageVersions => Set<MembershipPackageVersion>();
    public DbSet<MembershipPackageSubscription> MembershipPackageSubscriptions => Set<MembershipPackageSubscription>();
    public DbSet<MembershipPackage> MembershipPackages => Set<MembershipPackage>();
    public DbSet<MembershipApplication> MembershipApplications => Set<MembershipApplication>();
    public DbSet<MembershipInvitation> MembershipInvitations => Set<MembershipInvitation>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<MembershipBenefitDefinition> MembershipBenefitDefinitions => Set<MembershipBenefitDefinition>();
    public DbSet<MembershipPackageVersionBenefit> MembershipPackageVersionBenefits => Set<MembershipPackageVersionBenefit>();
    public DbSet<MembershipBenefitUsage> MembershipBenefitUsages => Set<MembershipBenefitUsage>();
    public DbSet<KnowledgeDocumentCategory> KnowledgeDocumentCategories => Set<KnowledgeDocumentCategory>();
    public DbSet<AssociationKnowledgeDocument> AssociationKnowledgeDocuments => Set<AssociationKnowledgeDocument>();
    public DbSet<AssociationAiPolicy> AssociationAiPolicies => Set<AssociationAiPolicy>();
    public DbSet<MembershipContact> MembershipContacts => Set<MembershipContact>();
    public DbSet<MembershipChangeRequest> MembershipChangeRequests => Set<MembershipChangeRequest>();
    public DbSet<MembershipHistory> MembershipHistories => Set<MembershipHistory>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<MemberOffer> MemberOffers => Set<MemberOffer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CompanyMembershipDbContext).Assembly);
    }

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

