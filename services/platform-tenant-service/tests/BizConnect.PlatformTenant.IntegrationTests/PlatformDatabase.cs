using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.IntegrationTests;

/// <summary>Disposable platform database with the feature and quota catalogs seeded.</summary>
public sealed class PlatformDatabase : IsolatedDatabase<PlatformTenantDbContext>
{
    protected override Task SeedAsync(PlatformTenantDbContext context) => new PlatformTenantSeed(context).SeedAsync();
    public override PlatformTenantDbContext Open() => new(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(ConnectionString).Options);
}
