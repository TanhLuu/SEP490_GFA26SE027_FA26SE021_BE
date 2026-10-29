using Microsoft.EntityFrameworkCore;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Report5;
namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<CommunityEventDbContext>
{
    public override CommunityEventDbContext Open() => new(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("community-event-service", "BizConnect.CommunityEvent.API"));
}
