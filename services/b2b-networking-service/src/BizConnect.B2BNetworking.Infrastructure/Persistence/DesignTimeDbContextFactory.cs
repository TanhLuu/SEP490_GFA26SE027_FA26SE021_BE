using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<B2BNetworkingDbContext>
{
    public B2BNetworkingDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<B2BNetworkingDbContext>()
            .UseNpgsql("Host=localhost;Database=b2b_networking_db").Options);
}

