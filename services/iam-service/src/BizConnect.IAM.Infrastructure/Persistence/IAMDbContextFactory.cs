using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.IAM.Infrastructure.Persistence;

// Design-time only: never embeds credentials or performs startup migrations.
public sealed class IAMDbContextFactory : IDesignTimeDbContextFactory<IAMDbContext>
{
    public IAMDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection for EF tooling.");
        return new IAMDbContext(new DbContextOptionsBuilder<IAMDbContext>()
            .UseNpgsql(connection).Options);
    }
}
