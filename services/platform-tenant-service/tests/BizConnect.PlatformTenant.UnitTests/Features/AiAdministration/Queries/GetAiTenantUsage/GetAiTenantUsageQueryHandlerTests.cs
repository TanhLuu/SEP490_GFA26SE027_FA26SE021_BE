using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiTenantUsage;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.AiAdministration.Queries.GetAiTenantUsage;

public sealed class GetAiTenantUsageQueryHandlerTests
{
    private static readonly Guid Second = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private readonly TestAccount _actor = new();
    private readonly FakeTenantReadStore _tenants = new();
    private readonly FakeAiAdministration _ai = new();

    private readonly TestClock _clock = new();
    private AiTenantUsagePageCache? _pages;

    private Task<AiTenantUsagePage> Read(string? search = null, int pageSize = 20) =>
        new GetAiTenantUsageQueryHandler(_actor, _tenants, _ai, _ai, _clock, pages: _pages).Handle(new(1, pageSize, search, "corr"), default);

    private void AiReports(params AiTenantMonthUsage[] rows) =>
        _ai.Results[AiAdminOperation.TenantsUsage] = new AiTenantsUsage(TestData.Now, TestData.Now.AddMonths(1), rows);

    [Fact]
    public async Task EachAssociationShowsItsQuestionsAnalysesAndRequests()
    {
        AiReports(new AiTenantMonthUsage(TestData.TenantId, 4, 20, 30, 2));

        var page = await Read();

        var row = Assert.Single(page.Items);
        Assert.Equal((7L, 4L, 20L, 30L, 2L), (row.ChatQuestionsUsed!.Value, row.AnalysesUsed, row.AnalysesLimit!.Value, row.Succeeded, row.Failed));
        Assert.Equal("Hoa Binh Association", row.LegalName);
    }

    [Fact]
    public async Task WholePageIsReadFromAiInOneCall()
    {
        _tenants.Tenants.Add(TestData.Tenant(id: Second));
        AiReports();

        await Read();

        var call = Assert.Single(_ai.Calls);
        Assert.Equal([TestData.TenantId, Second], ((AiTenantIds)call.Body!).TenantIds.Order());
    }

    [Fact]
    public async Task AssociationWithoutAiActivityShowsZero()
    {
        AiReports();

        var row = Assert.Single((await Read()).Items);

        Assert.Equal((0L, 0L, 0L), (row.AnalysesUsed, row.Succeeded, row.Failed));
        Assert.Null(row.AnalysesLimit);
    }

    [Fact]
    public async Task UnreadableMemberQuestionsDoNotFailThePage()
    {
        _tenants.Tenants.Add(TestData.Tenant(id: Second));
        _ai.UnreadableUsage.Add(Second);
        AiReports();

        var page = await Read();

        Assert.Null(page.Items.Single(r => r.TenantId == Second).ChatQuestionsUsed);
        Assert.Equal(7, page.Items.Single(r => r.TenantId == TestData.TenantId).ChatQuestionsUsed);
    }

    [Fact]
    public async Task NoMatchingAssociationDoesNotCallAi()
    {
        var page = await Read(search: "nothing like this");

        Assert.Empty(page.Items);
        Assert.Empty(_ai.Calls);
    }

    [Theory]
    [InlineData(TenantStatus.PENDING)]
    [InlineData(TenantStatus.PROVISIONING)]
    public async Task AssociationNotActivatedYetIsLeftOut(TenantStatus status)
    {
        _tenants.Tenants.Add(TestData.Tenant(status, Second));
        AiReports();

        var page = await Read();

        Assert.Equal([TestData.TenantId], page.Items.Select(r => r.TenantId));
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task ReopeningThePageWithinAMinuteIsServedFromCache()
    {
        _pages = new AiTenantUsagePageCache(_clock);
        AiReports(new AiTenantMonthUsage(TestData.TenantId, 1, 5, 2, 0));

        await Read();
        _clock.Now = _clock.Now.AddSeconds(59);
        var again = await Read();

        Assert.Single(_ai.Calls);
        Assert.Equal(2, Assert.Single(again.Items).Succeeded);
    }

    [Fact]
    public async Task PageIsReadAgainAfterAMinute()
    {
        _pages = new AiTenantUsagePageCache(_clock);
        AiReports();

        await Read();
        _clock.Now = _clock.Now.AddSeconds(61);
        await Read();

        Assert.Equal(2, _ai.Calls.Count);
    }

    [Fact]
    public async Task FailedPageIsNotKept()
    {
        _pages = new AiTenantUsagePageCache(_clock);
        _ai.Failure = new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE");
        await Assert.ThrowsAsync<AiAdministrationFailure>(() => Read());

        _ai.Failure = null;
        AiReports();
        await Read();

        Assert.Equal(2, _ai.Calls.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task PageSizeOutsideOneToFiftyIsRejected(int size)
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Read(pageSize: size));
    }

    [Fact]
    public async Task NonSuperAdminThrowsForbidden()
    {
        _actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Read());
    }
}
