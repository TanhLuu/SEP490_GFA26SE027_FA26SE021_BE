using BizConnect.B2BNetworking.Application.Insights;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification")]
public sealed class EngagementDashboardContextTests(PostgresFixture fixture)
{
    [Fact] public async Task ContextUsesSourceCompanyAndIndustryNamesAndCountsOnlyLiveTenantSellPosts()
    {
        await using var database=await fixture.DatabaseAsync();await using var db=database.Context();
        var company=Guid.NewGuid();var tenant=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        db.Companies.Add(new(){CompanyId=company,DisplayName="Doanh nghiệp A",Status="ACTIVE",SourceVersion=1,UpdatedAt=now});
        db.Industries.Add(new(){CompanyId=company,IndustryId=Guid.NewGuid(),IndustryName="Logistics"});
        BusinessNeed Post(string kind,Guid scope,int days=1,bool paused=false)
        {
            var at=now.AddDays(-days);var item=BusinessNeed.Create(company,Guid.NewGuid(),new("Nhu cầu kiểm thử","Nội dung kiểm thử",kind),[scope],at);
            item.Activate(item.Version,at,30);if(paused)item.Pause(item.Version,now);return item;
        }
        db.BusinessNeeds.AddRange(Post("SELL",tenant),Post("SELL",Guid.NewGuid()),Post("BUY",tenant),Post("SELL",tenant,40),Post("SELL",tenant,paused:true));
        await db.SaveChangesAsync();
        var context=(await new EngagementSignalReader(db).ReadAsync(new ReadEngagementSignals(tenant,company,now.AddDays(-30),now),default)).Context!;
        Assert.Equal("Doanh nghiệp A",context.CompanyName);Assert.Equal("Logistics",Assert.Single(context.Industries));Assert.Equal(1,context.ActiveSellPosts);
    }
}
