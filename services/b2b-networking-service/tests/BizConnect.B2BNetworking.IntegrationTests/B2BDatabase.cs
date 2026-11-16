using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Seeding;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.IntegrationTests;

/// <summary>Disposable B2B database after the service seed (standard measurement units).</summary>
public sealed class B2BDatabase : IsolatedDatabase<B2BNetworkingDbContext>
{
    // Production DI checks this exact name; the cluster is still disposable and isolated.
    protected override string DatabaseName => "b2b_networking_db";
    protected override Task SeedAsync(B2BNetworkingDbContext context) => new B2BNetworkingSeed(context).SeedAsync();
    public override B2BNetworkingDbContext Open() => new(new DbContextOptionsBuilder<B2BNetworkingDbContext>().UseNpgsql(ConnectionString).Options);
}
