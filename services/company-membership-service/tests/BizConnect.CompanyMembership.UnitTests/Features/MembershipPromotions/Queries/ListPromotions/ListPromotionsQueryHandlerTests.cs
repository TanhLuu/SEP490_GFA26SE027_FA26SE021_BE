using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Queries.ListPromotions;

public sealed class ListPromotionsQueryHandlerTests
{
    private readonly MembershipPromotionsWorld _w = new();

    private ListPromotionsQueryHandler Handler() => new(_w.Actions(), _w.Store, _w.Actor, _w.Clock);

    // Runs one day per index back in time, so a higher index started earlier.
    private MembershipPackagePromotion Past(MembershipPackage package, int index, string name) =>
        _w.Store.Seed(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(), TenantId = TestData.TenantId, PackageId = package.PackageId, Name = name,
            DiscountType = Domain.Enums.PromotionDiscountType.PERCENT, DiscountValue = 10, AppliesToNewPurchase = true,
            StartsAt = TestData.Now.AddDays(-30 - index), EndsAt = TestData.Now.AddDays(-29 - index),
            CreatedAt = TestData.Now.AddDays(-40), UpdatedAt = TestData.Now.AddDays(-40)
        });

    [Fact]
    public async Task ReturnsTenantPromotionsWithCurrentState()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await Handler().Handle(new(TestData.TenantId, package.PackageId), default);

        Assert.Equal("RUNNING", Assert.Single(result.Items).State);
        Assert.Equal((1, 20, 1), (result.Page, result.PageSize, result.Total));
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task CurrentKeepsRunningAndScheduledOnesAndEndedListsTheRest()
    {
        var package = TestData.Package(_w.Store);
        var running = _w.Seed(package);
        var scheduled = _w.Seed(package, future: true);
        var endedEarly = _w.Seed(package);
        endedEarly.EndedAt = TestData.Now.AddHours(-1);
        var past = Past(package, 0, "Ưu đãi tháng trước");

        var current = await Handler().Handle(new(TestData.TenantId, null, "CURRENT"), default);
        var ended = await Handler().Handle(new(TestData.TenantId, null, "ENDED"), default);

        Assert.Equal(new[] { scheduled.PromotionId, running.PromotionId }.Order(), current.Items.Select(x => x.Promotion.PromotionId).Order());
        Assert.Equal(new[] { endedEarly.PromotionId, past.PromotionId }.Order(), ended.Items.Select(x => x.Promotion.PromotionId).Order());
        Assert.All(ended.Items, x => Assert.Equal("ENDED", x.State));
    }

    [Fact]
    public async Task PagesNewestFirstAndSearchesByName()
    {
        var package = TestData.Package(_w.Store);
        var rows = Enumerable.Range(0, 25).Select(i => Past(package, i, i % 5 == 0 ? $"Ưu đãi Tết {i}" : $"Tri ân {i}")).ToArray();

        var second = await Handler().Handle(new(TestData.TenantId, null, "ENDED", null, 2, 20), default);
        var found = await Handler().Handle(new(TestData.TenantId, null, null, "  tết ", 1, 20), default);

        Assert.Equal(25, second.Total);
        Assert.Equal(rows.Skip(20).Select(x => x.PromotionId), second.Items.Select(x => x.Promotion.PromotionId));
        Assert.Equal(5, found.Total);
        Assert.All(found.Items, x => Assert.StartsWith("Ưu đãi Tết", x.Promotion.Name));
    }

    [Theory]
    [InlineData("RUNNING", null, 1, 20, "INVALID_STATUS")]
    [InlineData(null, null, 0, 20, "INVALID_PAGINATION")]
    [InlineData(null, null, 1, 101, "INVALID_PAGINATION")]
    public async Task RejectsAnInvalidFilter(string? status, string? search, int page, int size, string code)
    {
        await Expect.Failure(() => Handler().Handle(new(TestData.TenantId, null, status, search, page, size), default), code);
    }
}
