using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

public sealed class CompanyMembershipDbContext(DbContextOptions<CompanyMembershipDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CompanyMembershipDbContext).Assembly);
    }
}

