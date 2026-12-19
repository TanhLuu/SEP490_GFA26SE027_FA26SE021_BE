using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetMemberTradeOpportunities;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests.Features.Insights;

[Collection(TestCollection.Name)]
public sealed class MemberTradeOpportunityReaderTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly IntegrationWebApplicationFactory factory = new(fixture);
    public Task InitializeAsync() => fixture.ResetAsync();
    public async Task DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task OpenNeedsOfOtherMembersInTheSameIndustryAreListed()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        var now = DateTimeOffset.UtcNow;
        var (tenant, otherTenant, member, peer, stranger) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (food, steel) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var (company, name) in new[] { (member, "Hội viên"), (peer, "Công ty cùng ngành"), (stranger, "Công ty khác ngành") })
            db.Companies.Add(new CompanySearchProjection { CompanyId = company, DisplayName = name, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = now });
        db.Industries.Add(new CompanyIndustryProjection { CompanyId = member, IndustryId = food, IndustryName = "Thực phẩm" });
        db.Industries.Add(new CompanyIndustryProjection { CompanyId = peer, IndustryId = food, IndustryName = "Thực phẩm" });
        db.Industries.Add(new CompanyIndustryProjection { CompanyId = stranger, IndustryId = steel, IndustryName = "Thép" });
        void Need(Guid company, string title, Guid scope, BusinessNeedStatus status = BusinessNeedStatus.ACTIVE, int expiresInDays = 5, int publishedDaysAgo = 1)
        {
            var need = new BusinessNeed { BusinessNeedId = Guid.NewGuid(), CompanyId = company, CreatedByAccountId = Guid.NewGuid(), Title = title,
                Description = title, NeedType = NeedType.BUY, Status = status, CreatedAt = now.AddDays(-10), PublishedAt = now.AddDays(-publishedDaysAgo),
                UpdatedAt = now, ExpiresAt = now.AddDays(expiresInDays), Version = 1 };
            need.Scopes.Add(new BusinessNeedScope { BusinessNeedId = need.BusinessNeedId, TenantId = scope });
            db.BusinessNeeds.Add(need);
        }
        Need(peer, "Cần mua gạo", tenant, publishedDaysAgo: 2);
        Need(peer, "Cần mua đường", tenant, publishedDaysAgo: 1);
        Need(peer, "Đã đóng", tenant, BusinessNeedStatus.CLOSED);
        Need(peer, "Đã hết hạn", tenant, expiresInDays: -1);
        Need(peer, "Hiệp hội khác", otherTenant);
        Need(stranger, "Khác ngành", tenant);
        Need(member, "Nhu cầu của chính hội viên", tenant);
        await db.SaveChangesAsync();

        var result = await new MemberTradeOpportunityReader(db).ReadAsync(new GetMemberTradeOpportunitiesQuery(tenant, member), default);

        Assert.Equal(1, result.OwnActiveNeeds);
        Assert.Equal(["Cần mua đường", "Cần mua gạo"], result.PeerNeeds.Select(n => n.Title));
        Assert.All(result.PeerNeeds, n => Assert.Equal(("Công ty cùng ngành", "Thực phẩm", "BUY"), (n.CompanyName, n.Industry, n.NeedType)));
    }
}
