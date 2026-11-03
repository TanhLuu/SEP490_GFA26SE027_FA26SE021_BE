using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Report5;

namespace BizConnect.CompanyMembership.IntegrationTests;
public sealed class Report5Fixture : Report5Postgres<CompanyMembershipDbContext>
{
    public override CompanyMembershipDbContext Open() => new(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("company-membership-service", "BizConnect.CompanyMembership.API"));
}
