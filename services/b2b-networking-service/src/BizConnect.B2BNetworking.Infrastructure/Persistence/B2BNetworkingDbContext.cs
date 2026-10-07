using Microsoft.EntityFrameworkCore;
using BizConnect.B2BNetworking.Domain;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class B2BNetworkingDbContext(DbContextOptions<B2BNetworkingDbContext> options) : DbContext(options)
{
    public DbSet<CompanySearchProjection> Companies => Set<CompanySearchProjection>();
    public DbSet<CompanyIndustryProjection> Industries => Set<CompanyIndustryProjection>();
    public DbSet<CompanyCapabilityProjection> Capabilities => Set<CompanyCapabilityProjection>();
    public DbSet<CompanyMembershipProjection> Memberships => Set<CompanyMembershipProjection>();
    public DbSet<InboxMessage> Inbox => Set<InboxMessage>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<BusinessNeed> BusinessNeeds => Set<BusinessNeed>();
    public DbSet<BusinessNeedScope> BusinessNeedScopes => Set<BusinessNeedScope>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ProjectionModel.Configure(modelBuilder);
        BusinessNeedModel.Configure(modelBuilder);
    }
}

