using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Seeding;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>Disposable company database after the service seed (industry catalog).</summary>
public sealed class CompanyDatabase : IsolatedDatabase<CompanyMembershipDbContext>
{
    protected override Task SeedAsync(CompanyMembershipDbContext context) => new CompanyMembershipSeed(context).SeedAsync();
    public override CompanyMembershipDbContext Open() => new(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(ConnectionString).Options);
}
