using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[CollectionDefinition("PostgreSQL",DisableParallelization=true)]
public sealed class DatabaseCollection:ICollectionFixture<DatabaseFixture>{}
public sealed class TestClock(DateTimeOffset current):TimeProvider
{public DateTimeOffset Current{get;set;}=current;public override DateTimeOffset GetUtcNow()=>Current;}
public sealed class DatabaseFixture:IAsyncLifetime
{
    public string Connection=>Environment.GetEnvironmentVariable("INSIGHTS_TEST_DB_CONNECTION")??throw new InvalidOperationException("An isolated owned PostgreSQL database is required; tests are never silently skipped.");
    public string Root{get;}=Path.Combine(Path.GetTempPath(),"bizconnect-insights-tests-"+Guid.NewGuid().ToString("N"));
    public TestClock Clock{get;}=new(new DateTimeOffset(2026,10,8,12,0,0,TimeSpan.Zero));
    public InsightsAuditDbContext Open()=>new(new DbContextOptionsBuilder<InsightsAuditDbContext>().UseNpgsql(Connection).Options);
    public IConfiguration Config=>new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Exports:LifetimeMinutes","1"},{"Exports:PdfFontFamily",OperatingSystem.IsWindows()?"Arial":"DejaVu Sans"}}).Build();
    public ReportingStore Store(InsightsAuditDbContext db,IExportFiles? files=null)=>new(db,files??new LocalExportFiles(Root),Clock,Config);
    public async Task InitializeAsync(){await using var db=Open();await db.Database.MigrateAsync();}
    public Task DisposeAsync(){if(Directory.Exists(Root))Directory.Delete(Root,true);return Task.CompletedTask;}
    public OwnerEvidence Evidence(Guid tenant)=>new(Guid.NewGuid(),"company-membership-service","company.membership.activated.v1",1,tenant,"BUSINESS","MembershipActivated","Membership",Guid.NewGuid(),"SUCCESS",null,Guid.NewGuid(),Clock.Current.AddHours(-1));
    public OwnerMetric Metric(Guid tenant,string code="MEMBERSHIP_ACTIVE",decimal value=3)=>new("company-membership-service",code,tenant,"NONE",null,null,value,null,new DateTimeOffset(Clock.Current.UtcDateTime.Date,TimeSpan.Zero),new DateTimeOffset(Clock.Current.UtcDateTime.Date.AddDays(1),TimeSpan.Zero),Clock.Current);
}
