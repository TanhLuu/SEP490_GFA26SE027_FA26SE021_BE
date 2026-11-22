using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<InsightsAuditDbContext>
{
    public InsightsAuditDbContext CreateDbContext(string[] args)=>new(new DbContextOptionsBuilder<InsightsAuditDbContext>().UseNpgsql("Host=localhost;Database=insights_audit_db").Options);
}
