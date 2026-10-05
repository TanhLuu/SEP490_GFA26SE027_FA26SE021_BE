using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence;

public sealed class CompanyMembershipDbContextFactory : IDesignTimeDbContextFactory<CompanyMembershipDbContext>
{
    public CompanyMembershipDbContext CreateDbContext(string[] args)
    {
        // Tooling has no credential fallback; the deployment/test supplies its own connection externally.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection externally for EF tooling.");
        return new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>()
            .UseNpgsql(connection).Options);
    }
}
