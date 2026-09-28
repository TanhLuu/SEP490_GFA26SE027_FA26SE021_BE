using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence;

public sealed class IAMDbContext(DbContextOptions<IAMDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IAMDbContext).Assembly);
    }
}

