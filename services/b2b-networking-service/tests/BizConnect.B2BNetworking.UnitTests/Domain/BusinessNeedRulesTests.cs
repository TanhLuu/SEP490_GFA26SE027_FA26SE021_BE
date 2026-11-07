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
        BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY"), [_tenant], T0, expiresAt);

    private BusinessNeed Published(DateTimeOffset? expiresAt = null)
    {
        var need = Draft(expiresAt);
        need.Activate(0, T0);
        return need;
    }

    private static string Violation(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;

    // FN-033-01 Compose and edit BUY/SELL posts
    [Fact, UnitCase("FN-033-01", "UTCID01", "N", Pre = "Owner; one eligible association", Input = "BUY post 'Cần mua 500 thùng carton' for T1", Return = "Post DRAFT, version 0")]
    public void FN033_01_UTCID01_NewPostStartsAsDraft()
    {
        var need = Draft();

        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
        Assert.Equal(0, need.Version);
    }

    [Fact, UnitCase("FN-033-01", "UTCID02", "A", Pre = "Owner", Input = "no association scope", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_SCOPES")]
    public void FN033_01_UTCID02_ScopeIsRequired() =>
        Assert.Equal("INVALID_NEED_SCOPES", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tiêu đề", "Mô tả", "BUY"), [])));

    [Fact, UnitCase("FN-033-01", "UTCID03", "A", Pre = "Type must be BUY or SELL", Input = "type=RENT", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID03_UnknownTypeIsRejected() =>
        Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tiêu đề", "Mô tả", "RENT"), [_tenant])));

    [Fact, UnitCase("FN-033-01", "UTCID04", "B", Pre = "Title max 250 characters", Input = "title of 251 characters", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID04_TitleOver250IsRejected() =>
        Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails(new string('t', 251), "Mô tả", "BUY"), [_tenant])));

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

    [Fact, UnitCase("FN-033-02", "UTCID03", "A", Pre = "Post still DRAFT", Input = "pause", Return = "Still DRAFT", Exception = "BusinessNeedRuleViolation INVALID_NEED_TRANSITION")]
    public void FN033_02_UTCID03_DraftCannotBePaused() => Assert.Equal("INVALID_NEED_TRANSITION", Violation(() => Draft().Pause(0, T0)));

    [Fact, UnitCase("FN-033-02", "UTCID04", "N", Pre = "ACTIVE post", Input = "close", Return = "CLOSED")]
    public void FN033_02_UTCID04_Close()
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

    [Fact, UnitCase("FN-033-03", "UTCID02", "B", Pre = "ACTIVE post whose end is exactly now", Input = "check display at T0", Return = "Display ended (hidden automatically)")]
    public void FN033_03_UTCID02_DisplayEndsAtEndDate() => Assert.True(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, T0, T0));

    [Fact, UnitCase("FN-033-03", "UTCID03", "A", Pre = "Post display ended yesterday", Input = "change end to T0+30d", Return = "Unchanged",
        Exception = "BusinessNeedRuleViolation NEED_DISPLAY_ENDED")]
    public void FN033_03_UTCID03_EndedPostCannotBeExtended()
    {
        var need = BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Tiêu đề", "Mô tả", "BUY"), [_tenant], T0.AddDays(-31), T0.AddDays(-1));
        need.Activate(0, T0.AddDays(-31));

        Assert.Equal("NEED_DISPLAY_ENDED", Violation(() => need.ChangeExpiry(1, T0.AddDays(30), T0)));
    }

    [Fact, UnitCase("FN-033-03", "UTCID04", "B", Pre = "ACTIVE post", Input = "new end equal to the current time", Return = "Unchanged", Exception = "BusinessNeedRuleViolation INVALID_NEED_EXPIRY")]
    public void FN033_03_UTCID04_EndMustBeInTheFuture() =>
        Assert.Equal("INVALID_NEED_EXPIRY", Violation(() => Published(T0.AddDays(5)).ChangeExpiry(1, T0.AddDays(1), T0.AddDays(1))));

    // FN-034-01 Search and filter trade needs
    [Fact, UnitCase("FN-034-01", "UTCID01", "N", Pre = "ACTIVE post; owner active; same association; both members", Input = "can the caller find it?", Return = "Yes")]
    public void FN034_01_UTCID01_ActivePostIsFound() => Assert.True(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, true, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID02", "A", Pre = "Post PAUSED", Input = "can the caller find it?", Return = "No")]
    public void FN034_01_UTCID02_PausedPostIsHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.PAUSED, true, true, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID03", "A", Pre = "Post of another association", Input = "can the caller find it?", Return = "No")]
    public void FN034_01_UTCID03_OtherAssociationIsHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, false, true, true));

    [Fact, UnitCase("FN-034-01", "UTCID04", "B", Pre = "ACTIVE post that ended 1 second ago", Input = "status at T0", Return = "No longer ACTIVE (leaves search)")]
    public void FN034_01_UTCID04_JustEndedLeavesSearch() =>
        Assert.NotEqual(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(BusinessNeedStatus.ACTIVE, T0.AddSeconds(-1), T0));

    // FN-034-02 View trade post detail
    [Fact, UnitCase("FN-034-02", "UTCID01", "N", Pre = "ACTIVE post shown until T0+5d", Input = "status at T0", Return = "ACTIVE (detail visible)")]
    public void FN034_02_UTCID01_ActivePostIsVisible() =>
        Assert.Equal(BusinessNeedStatus.ACTIVE, BusinessNeedPolicy.EffectiveStatus(BusinessNeedStatus.ACTIVE, T0.AddDays(5), T0));

    [Fact, UnitCase("FN-034-02", "UTCID02", "A", Pre = "Owner company suspended", Input = "can the caller open it?", Return = "No")]
    public void FN034_02_UTCID02_SuspendedOwnerIsHidden() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, false, true, true, true));

    [Fact, UnitCase("FN-034-02", "UTCID03", "A", Pre = "Caller no longer a member", Input = "can the caller open it?", Return = "No")]
    public void FN034_02_UTCID03_FormerMemberCannotOpen() => Assert.False(BusinessNeedPolicy.CanDiscover(BusinessNeedStatus.ACTIVE, true, true, false, true));

    [Fact, UnitCase("FN-033-03", "UTCID05", "A", Pre = "ACTIVE post already shown 30 days ahead", Input = "extend to the default period", Return = "Unchanged",
        Exception = "BusinessNeedRuleViolation NEED_DISPLAY_EXTENSION_NOT_NEEDED")]
    public void FN033_03_UTCID05_NothingToExtend() => Assert.Equal("NEED_DISPLAY_EXTENSION_NOT_NEEDED", Violation(() => Published().ChangeExpiry(1, null, T0)));

    [Fact, UnitCase("FN-033-03", "UTCID06", "N", Pre = "ACTIVE post shown until T0+5d", Input = "extend to the default period at T0+1d", Return = "Shown until T0+31d (30 days from now)")]
    public void FN033_03_UTCID06_ExtendToDefaultPeriod()
    {
        var need = Published(T0.AddDays(5));
        need.ChangeExpiry(1, null, T0.AddDays(1));

        Assert.Equal(T0.AddDays(31), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID07", "N", Pre = "DRAFT post with an end date", Input = "clear the end date", Return = "No end date until it is published")]
    public void FN033_03_UTCID07_DraftCanClearEndDate()
    {
        var need = Draft(T0.AddDays(10));
        need.ChangeExpiry(0, null, T0);

        Assert.Null(need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID08", "A", Pre = "Post CLOSED", Input = "change end to T0+10d", Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_TERMINAL_STATE")]
    public void FN033_03_UTCID08_ClosedPostIsFinal()
    {
        var need = Published();
        need.Close(1, T0);

        Assert.Equal("NEED_TERMINAL_STATE", Violation(() => need.ChangeExpiry(2, T0.AddDays(10), T0)));
    }

    [Fact, UnitCase("FN-033-03", "UTCID09", "A", Pre = "Composing a post", Input = "end date one hour in the past", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_EXPIRY")]
    public void FN033_03_UTCID09_EndDateMustBeInTheFuture() => Assert.Equal("INVALID_NEED_EXPIRY", Violation(() => Draft(T0.AddHours(-1))));

    private static readonly Guid Thung = Guid.NewGuid(), Cai = Guid.NewGuid();

    private BusinessNeed Post(string direction, BusinessNeedTradeDetails trade) =>
        BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Ly giấy", "Ly giấy in logo", direction, trade), [_tenant], T0);

    [Fact, UnitCase("FN-033-01", "UTCID10", "N", Pre = "Owner composing a SELL post", Input = "1.000 thùng, spec ' Ly giấy 12oz ', minimum 100 thùng, 1 thùng = 50 cái",
        Return = "Specification trimmed; minimum order and packaging saved")]
    public void FN033_01_UTCID10_SellPostKeepsSpecificationMinimumAndPackaging()
    {
        var need = Post("SELL", new(Quantity: 1000, UnitId: Thung, Specification: " Ly giấy 12oz ", MinOrderQuantity: 100, PackContentQuantity: 50, PackContentUnitId: Cai));

        Assert.Equal(("Ly giấy 12oz", 100m, 50m, Cai), (need.Specification, need.MinOrderQuantity, need.PackContentQuantity, need.PackContentUnitId));
        Assert.Equal(need.Specification, need.Trade().Specification);
    }

    [Fact, UnitCase("FN-033-01", "UTCID11", "A", Pre = "Owner composing a BUY post", Input = "minimum order 100", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_MIN_ORDER")]
    public void FN033_01_UTCID11_MinimumOrderIsForSellPostsOnly() =>
        Assert.Equal("INVALID_NEED_MIN_ORDER", Violation(() => Post("BUY", new(Quantity: 1000, UnitId: Thung, MinOrderQuantity: 100))));

    [Fact, UnitCase("FN-033-01", "UTCID12", "A", Pre = "SELL post of 1.000 thùng", Input = "minimum order 1.001", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_MIN_ORDER")]
    public void FN033_01_UTCID12_MinimumAboveQuantityIsRejected() =>
        Assert.Equal("INVALID_NEED_MIN_ORDER", Violation(() => Post("SELL", new(Quantity: 1000, UnitId: Thung, MinOrderQuantity: 1001))));

    [Fact, UnitCase("FN-033-01", "UTCID13", "B", Pre = "SELL post of 1.000 thùng", Input = "minimum order 1.000 (equal)", Return = "Post saved with the minimum")]
    public void FN033_01_UTCID13_MinimumEqualToQuantityIsAccepted() =>
        Assert.Equal(1000m, Post("SELL", new(Quantity: 1000, UnitId: Thung, MinOrderQuantity: 1000)).MinOrderQuantity);

    [Fact, UnitCase("FN-033-01", "UTCID14", "A", Pre = "SELL post in thùng", Input = "packaging quantity 50 without its unit", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_PACKAGING")]
    public void FN033_01_UTCID14_PackagingNeedsBothParts() =>
        Assert.Equal("INVALID_NEED_PACKAGING", Violation(() => Post("SELL", new(Quantity: 1000, UnitId: Thung, PackContentQuantity: 50))));

    [Fact, UnitCase("FN-033-01", "UTCID15", "A", Pre = "SELL post in thùng", Input = "1 thùng = 50 thùng", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_PACKAGING")]
    public void FN033_01_UTCID15_PackagingInTheSameUnitIsRejected() =>
        Assert.Equal("INVALID_NEED_PACKAGING", Violation(() => Post("SELL", new(Quantity: 1000, UnitId: Thung, PackContentQuantity: 50, PackContentUnitId: Thung))));

    [Fact, UnitCase("FN-033-01", "UTCID16", "B", Pre = "Specification max 300 characters", Input = "specification of 301 characters", Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_SPECIFICATION")]
    public void FN033_01_UTCID16_SpecificationOver300IsRejected() =>
        Assert.Equal("INVALID_NEED_SPECIFICATION", Violation(() => Post("BUY", new(Specification: new string('x', 301)))));

    [Fact, UnitCase("FN-033-01", "UTCID17", "N", Pre = "SELL post with specification, packaging and minimum", Input = "text projected to AI matching",
        Return = "Text names the specification, the packaging and the minimum order")]
    public void FN033_01_UTCID17_MatchingTextCarriesNewTerms()
    {
        var text = new BusinessNeedTradeDetails(Quantity: 1000, UnitId: Thung, Specification: "Ly giấy 12oz", MinOrderQuantity: 100, PackContentQuantity: 50, PackContentUnitId: Cai)
            .EvidenceText("thùng", includeLocation: false, "cái");

        Assert.Contains("Quy cách: Ly giấy 12oz", text);
        Assert.Contains("Đóng gói: 1 thùng = 50 cái", text);
        Assert.Contains("Đơn tối thiểu: 100 thùng", text);
    }
}
