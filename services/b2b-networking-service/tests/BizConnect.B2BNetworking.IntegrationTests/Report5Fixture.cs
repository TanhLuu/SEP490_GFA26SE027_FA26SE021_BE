using Microsoft.EntityFrameworkCore;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.Report5;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<B2BNetworkingDbContext>
{
    // Production DI deliberately checks this exact name. The cluster is still disposable and isolated.
    protected override string DatabaseName => "b2b_networking_db";
    public override B2BNetworkingDbContext Open() => new(new DbContextOptionsBuilder<B2BNetworkingDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("b2b-networking-service", "BizConnect.B2BNetworking.API"));
}
