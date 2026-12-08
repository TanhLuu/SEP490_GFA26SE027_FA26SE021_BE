using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands.EndPromotion;

public sealed class EndPromotionCommandHandlerTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact]
    public async Task EndsRunningPromotionImmediately()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default);

        Assert.Equal("ENDED", result.State);
        Assert.Equal(TestData.Now, _w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task ScheduledPromotionCannotBeEndedAsRunning()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        await Expect.Failure(() => new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default), "PROMOTION_NOT_RUNNING");
        Assert.Null(_w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task MissingPromotionThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, Guid.NewGuid()), default));
    }
}
