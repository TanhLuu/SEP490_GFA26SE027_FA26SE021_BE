using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Domain;

public sealed class BusinessNeedRulesTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _me = Guid.NewGuid();

    private BusinessNeed Draft(DateTimeOffset? expiresAt = null) =>
        BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId), [_tenant], T0, expiresAt);

    private BusinessNeed Published(DateTimeOffset? expiresAt = null)
    {
        var need = Draft(expiresAt);
        need.Activate(0, T0);
        return need;
    }

    private static string Violation(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;

    [Fact, UnitCase("FN-033-01", "UTCID04", "B", Pre = "Title max 250 characters", Input = "title of 251 characters", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID04_TitleOver250IsRejected() =>
        Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails(new string('t', 251), "Mô tả", "BUY", ProductCategoryId: TestData.ProductCategoryId), [_tenant])));

    [Fact, UnitCase("FN-033-01", "UTCID05", "B", Pre = "Post at version 0", Input = "edit with version 99", Return = "Refused", Exception = "BusinessNeedRuleViolation NEED_VERSION_CONFLICT")]
    public void FN033_01_UTCID05_StaleVersionIsRejected() => Assert.Equal("NEED_VERSION_CONFLICT", Violation(() => Draft().CheckVersion(99)));

    // FN-033-02 Publish, pause and close posts
    [Fact, UnitCase("FN-033-02", "UTCID01", "N", Pre = "DRAFT post without expiry", Input = "publish at T0", Return = "ACTIVE; shown until T0 + 30 days")]
    public void FN033_02_UTCID01_PublishUsesDefaultPeriod()
    {
        var need = Published();

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Equal(T0.AddDays(30), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-02", "UTCID02", "N", Pre = "ACTIVE post shown until T0+10d", Input = "pause, then publish again", Return = "ACTIVE; end date unchanged")]
    public void FN033_02_UTCID02_PauseNeverExtendsPeriod()
    {
        var need = Published(T0.AddDays(10));
        need.Pause(1, T0);
        need.Activate(2, T0);

        Assert.Equal(T0.AddDays(10), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-02", "UTCID06", "A", Pre = "Post still DRAFT", Input = "pause", Return = "Still DRAFT", Exception = "BusinessNeedRuleViolation INVALID_NEED_TRANSITION")]
    public void FN033_02_UTCID06_DraftCannotBePaused() => Assert.Equal("INVALID_NEED_TRANSITION", Violation(() => Draft().Pause(0, T0)));

    [Fact, UnitCase("FN-033-02", "UTCID03", "N", Pre = "ACTIVE post", Input = "close", Return = "CLOSED")]
    public void FN033_02_UTCID03_Close()
    {
        var need = Published();
        need.Close(1, T0);

        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    // FN-033-03 View and change the allowed display period
    [Fact, UnitCase("FN-033-03", "UTCID01", "N", Pre = "ACTIVE post shown until T0+5d", Input = "change end to T0+20d at T0+1d", Return = "Shown until T0+20d")]
    public void FN033_03_UTCID01_ChangeEndDate()
    {
        var need = Published(T0.AddDays(5));
        need.ChangeExpiry(1, T0.AddDays(20), T0.AddDays(1));

        Assert.Equal(T0.AddDays(20), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID03", "B", Pre = "ACTIVE post whose end is exactly now", Input = "check display at T0", Return = "Display ended (hidden automatically)")]
    public void FN033_03_UTCID03_DisplayEndsAtEndDate() => Assert.True(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, T0, T0));

    // FN-034-01 Search and filter trade needs
    [Fact, UnitCase("FN-034-01", "UTCID03", "B", Pre = "ACTIVE post that ended 1 second ago", Input = "status at T0", Return = "No longer ACTIVE (leaves search)")]
    public void FN034_01_UTCID03_JustEndedLeavesSearch() =>
        Assert.NotEqual(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(BusinessNeedStatus.ACTIVE, T0.AddSeconds(-1), T0));

    [Fact, UnitCase("FN-033-03", "UTCID02", "A", Pre = "Post CLOSED", Input = "change end to T0+10d", Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_TERMINAL_STATE")]
    public void FN033_03_UTCID02_ClosedPostIsFinal()
    {
        var need = Published();
        need.Close(1, T0);

        Assert.Equal("NEED_TERMINAL_STATE", Violation(() => need.ChangeExpiry(2, T0.AddDays(10), T0)));
    }

    private static readonly Guid Thung = Guid.NewGuid(), Cai = Guid.NewGuid();

    private BusinessNeed Post(string direction, BusinessNeedTradeDetails trade) =>
        BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Ly giấy", "Ly giấy in logo", direction, trade, ProductCategoryId: TestData.ProductCategoryId), [_tenant], T0);

    [Fact, UnitCase("FN-033-01", "UTCID03", "A", Pre = "Owner composing a BUY post", Input = "minimum order 100", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_MIN_ORDER")]
    public void FN033_01_UTCID03_MinimumOrderIsForSellPostsOnly() =>
        Assert.Equal("INVALID_NEED_MIN_ORDER", Violation(() => Post("BUY", new(Quantity: 1000, UnitId: Thung, MinOrderQuantity: 100))));

    [Fact, UnitCase("FN-033-01", "UTCID06", "B", Pre = "SELL post of 1.000 thùng", Input = "minimum order 1.000 (equal)", Return = "Post saved with the minimum")]
    public void FN033_01_UTCID06_MinimumEqualToQuantityIsAccepted() =>
        Assert.Equal(1000m, Post("SELL", new(Quantity: 1000, UnitId: Thung, MinOrderQuantity: 1000)).MinOrderQuantity);

    [Fact, UnitCase("FN-033-01", "UTCID07", "B", Pre = "Specification max 300 characters", Input = "specification of 301 characters", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_SPECIFICATION")]
    public void FN033_01_UTCID07_SpecificationOver300IsRejected() =>
        Assert.Equal("INVALID_NEED_SPECIFICATION", Violation(() => Post("BUY", new(Specification: new string('x', 301)))));

    [Fact, UnitCase("FN-033-01", "UTCID02", "N", Pre = "SELL post with specification, packaging and minimum", Input = "text projected to AI matching",
        Return = "Text names the specification, the packaging and the minimum order")]
    public void FN033_01_UTCID02_MatchingTextCarriesNewTerms()
    {
        var text = new BusinessNeedTradeDetails(Quantity: 1000, UnitId: Thung, Specification: "Ly giấy 12oz", MinOrderQuantity: 100, PackContentQuantity: 50, PackContentUnitId: Cai)
            .EvidenceText("thùng", includeLocation: false, "cái");

        Assert.Contains("Quy cách: Ly giấy 12oz", text);
        Assert.Contains("Đóng gói: 1 thùng = 50 cái", text);
        Assert.Contains("Đơn tối thiểu: 100 thùng", text);
    }
}
