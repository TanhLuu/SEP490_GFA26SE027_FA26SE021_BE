using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-02 End or delete a promotion
public sealed class EndPromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact, UnitCase("FN-029-02", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN029_02_UTCID03_EndsRunningPromotionImmediately()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default);

        Assert.Equal("ENDED", result.State);
        Assert.Equal(TestData.Now, _w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-029-02", "UTCID04", "A", Pre = "Promotion starts tomorrow", Input = "Valid request",
        Return = "No premature end", Exception = "BusinessException:409")]
    public async Task FN029_02_UTCID04_ScheduledPromotionCannotBeEndedAsRunning()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        await Expect.Failure(() => new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default), "PROMOTION_NOT_RUNNING");
        Assert.Null(_w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
