using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence;

public sealed class PlatformTenantDbContextFactory
    : IDesignTimeDbContextFactory<PlatformTenantDbContext>
{
    public PlatformTenantDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings__DefaultConnection must be set to run EF Core design-time commands.");
        }

        var options = new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new PlatformTenantDbContext(options);
    }
}
