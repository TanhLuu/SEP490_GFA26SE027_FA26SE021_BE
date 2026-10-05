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
    public DbSet<MembershipTier> MembershipTiers => Set<MembershipTier>();
    public DbSet<MembershipTierBenefit> MembershipTierBenefits => Set<MembershipTierBenefit>();
    public DbSet<MembershipApplication> MembershipApplications => Set<MembershipApplication>();
    public DbSet<MembershipApplicationDocument> MembershipApplicationDocuments => Set<MembershipApplicationDocument>();
    public DbSet<MembershipInformationRequest> MembershipInformationRequests => Set<MembershipInformationRequest>();
    public DbSet<MembershipInvitation> MembershipInvitations => Set<MembershipInvitation>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<MembershipContact> MembershipContacts => Set<MembershipContact>();
    public DbSet<MembershipChangeRequest> MembershipChangeRequests => Set<MembershipChangeRequest>();
    public DbSet<MembershipHistory> MembershipHistories => Set<MembershipHistory>();
    public DbSet<OrganizationUnitType> OrganizationUnitTypes => Set<OrganizationUnitType>();
    public DbSet<OrganizationUnit> OrganizationUnits => Set<OrganizationUnit>();
    public DbSet<OrganizationUnitMembership> OrganizationUnitMemberships => Set<OrganizationUnitMembership>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<MemberOffer> MemberOffers => Set<MemberOffer>();
    public DbSet<MembershipTag> MembershipTags => Set<MembershipTag>();
    public DbSet<MembershipTagAssignment> MembershipTagAssignments => Set<MembershipTagAssignment>();
    public DbSet<MembershipRequirement> MembershipRequirements => Set<MembershipRequirement>();
    public DbSet<MembershipApplicationRequirement> MembershipApplicationRequirements => Set<MembershipApplicationRequirement>();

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

