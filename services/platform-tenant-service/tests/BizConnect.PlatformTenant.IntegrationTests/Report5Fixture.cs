using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.Report5;

namespace BizConnect.PlatformTenant.IntegrationTests;
public sealed class Report5Fixture : Report5Postgres<PlatformTenantDbContext>
{
    public override PlatformTenantDbContext Open() => new(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("platform-tenant-service", "BizConnect.PlatformTenant.API"));
}
