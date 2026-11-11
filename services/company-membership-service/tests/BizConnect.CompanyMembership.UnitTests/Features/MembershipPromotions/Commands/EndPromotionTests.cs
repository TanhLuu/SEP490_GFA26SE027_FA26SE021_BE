using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPromotions.Commands;

// FN-029-02 End or delete an offer based on conditions
public sealed class EndPromotionTests
{
    private readonly MembershipPromotionsWorld _w = new();

    [Fact, UnitCase("FN-029-02", "UTCID02", "N", Pre = "Promotion running", Input = "End it now",
        Return = "State ENDED at the current time", Exception = "None")]
    public async Task FN029_02_UTCID02_EndsRunningPromotionImmediately()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package);

        var result = await new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default);

        Assert.Equal("ENDED", result.State);
        Assert.Equal(TestData.Now, _w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-029-02", "UTCID03", "A", Pre = "Promotion starts tomorrow", Input = "End it",
        Return = "Not ended; nothing saved", Exception = "BusinessException 409 PROMOTION_NOT_RUNNING")]
    public async Task FN029_02_UTCID03_ScheduledPromotionCannotBeEndedAsRunning()
    {
        var package = TestData.Package(_w.Store);
        var row = _w.Seed(package, future: true);

        await Expect.Failure(() => new EndPromotionCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(TestData.TenantId, row.PromotionId), default), "PROMOTION_NOT_RUNNING");
        Assert.Null(_w.Store.Rows<MembershipPackagePromotion>().Single().EndedAt);
        Assert.Equal(0, _w.Store.Saves);
    }
}
