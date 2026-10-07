using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.CommunityEvent.API;

public sealed class CommunityEventDesignTimeFactory : IDesignTimeDbContextFactory<CommunityEventDbContext>
{
    public CommunityEventDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CommunityEventDbContext>();
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        // Generating/checking migrations requires no credentials or live database.
        if (string.IsNullOrWhiteSpace(connection)) options.UseNpgsql();
        else options.UseNpgsql(connection);
        return new CommunityEventDbContext(options.Options);
    }
}
