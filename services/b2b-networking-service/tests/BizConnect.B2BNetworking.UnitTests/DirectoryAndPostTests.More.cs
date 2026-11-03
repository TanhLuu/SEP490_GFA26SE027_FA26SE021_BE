using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

/// <summary>Additional FN-033/044 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class DirectoryAndPostTests
{
    private static string Violation(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;
    private BusinessNeed Published(DateTimeOffset? expiresAt = null)
    {
        var need = Draft(expiresAt);
        need.Activate(0, T0);
        return need;
    }

    // FN-033-01
    [Fact, UnitCase("FN-033-01", "UTCID05", "B", Pre = "Title max 250 characters", Input = "title of 251 characters",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID05_TitleTooLong()
        => Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails(new string('t', 251), "Mo ta", "BUY"), [_tenant])));

    [Fact, UnitCase("FN-033-01", "UTCID06", "A", Pre = "Type must be BUY or SELL", Input = "type=RENT",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID06_UnknownType()
        => Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta", "RENT"), [_tenant])));

    [Fact, UnitCase("FN-033-01", "UTCID07", "B", Pre = "Owner", Input = "scopes=[T1, T1, T2] (duplicate)",
        Return = "2 distinct association scopes")]
    public void FN033_01_UTCID07_DuplicateScopesMerged()
    {
        var other = Guid.NewGuid();
        Assert.Equal(2, BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta", "SELL"), [_tenant, _tenant, other]).Length);
    }

    [Fact, UnitCase("FN-033-01", "UTCID08", "A", Pre = "Owner", Input = "scope contains Guid.Empty",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_SCOPES")]
    public void FN033_01_UTCID08_EmptyScopeId()
        => Assert.Equal("INVALID_NEED_SCOPES", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [Guid.Empty])));

    [Fact, UnitCase("FN-033-01", "UTCID09", "N", Pre = "DRAFT post version 0", Input = "Update(title='  Can mua 800 thung  ', SELL, version 0)",
        Return = "Title trimmed; type SELL; version 1")]
    public void FN033_01_UTCID09_UpdateDraft()
    {
        var need = Draft();
        need.Update(new BusinessNeedDetails("  Can mua 800 thung  ", "Mo ta moi", "SELL"), [_tenant], 0, T0);
        Assert.Equal("Can mua 800 thung", need.Title);
        Assert.Equal(NeedType.SELL, need.NeedType);
        Assert.Equal(1, need.Version);
    }

    [Fact, UnitCase("FN-033-01", "UTCID10", "A", Pre = "Post CLOSED", Input = "Update(...)",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_TERMINAL_STATE")]
    public void FN033_01_UTCID10_UpdateClosed()
    {
        var need = Published();
        need.Close(1, T0);
        Assert.Equal("NEED_TERMINAL_STATE", Violation(() => need.Update(new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [_tenant], 2, T0)));
    }

    [Fact, UnitCase("FN-033-01", "UTCID11", "A", Pre = "Owner", Input = "companyId = Guid.Empty",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_OWNER")]
    public void FN033_01_UTCID11_EmptyOwner()
        => Assert.Equal("INVALID_NEED_OWNER", Violation(() => BusinessNeedRules.Create(Guid.Empty, Guid.NewGuid(), new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [_tenant], T0)));

    [Fact, UnitCase("FN-033-01", "UTCID12", "B", Pre = "Post version 0", Input = "CheckVersion(-1)",
        Return = "Refused", Exception = "BusinessNeedRuleViolation INVALID_EXPECTED_VERSION")]
    public void FN033_01_UTCID12_NegativeVersion()
        => Assert.Equal("INVALID_EXPECTED_VERSION", Violation(() => Draft().CheckVersion(-1)));

    // FN-033-02
    [Fact, UnitCase("FN-033-02", "UTCID05", "A", Pre = "Post already ACTIVE", Input = "Activate() again",
        Return = "Status ACTIVE", Exception = "BusinessNeedRuleViolation INVALID_NEED_TRANSITION")]
    public void FN033_02_UTCID05_ActivateActive()
        => Assert.Equal("INVALID_NEED_TRANSITION", Violation(() => Published().Activate(1, T0)));

    [Fact, UnitCase("FN-033-02", "UTCID06", "A", Pre = "DRAFT post whose delivery deadline was yesterday", Input = "Activate()",
        Return = "Status DRAFT", Exception = "BusinessNeedRuleViolation NEED_DELIVERY_WINDOW_ELAPSED")]
    public void FN033_02_UTCID06_DeliveryWindowElapsed()
    {
        var need = BusinessNeedRules.Create(_me, Guid.NewGuid(), new BusinessNeedDetails("Tieu de", "Mo ta", "BUY", new BusinessNeedTradeDetails(RequiredUntil: T0.AddDays(-1))), [_tenant], T0.AddDays(-5));
        Assert.Equal("NEED_DELIVERY_WINDOW_ELAPSED", Violation(() => need.Activate(0, T0)));
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
    }

    [Fact, UnitCase("FN-033-02", "UTCID07", "N", Pre = "DRAFT post", Input = "Activate at T0",
        Return = "PublishedAt = T0; later re-activation keeps it")]
    public void FN033_02_UTCID07_PublishedAtKept()
    {
        var need = Published();
        need.Pause(1, T0.AddDays(1));
        need.Activate(2, T0.AddDays(2));
        Assert.Equal(T0, need.PublishedAt);
    }

    [Fact, UnitCase("FN-033-02", "UTCID08", "A", Pre = "Post CLOSED", Input = "Close() again",
        Return = "Status CLOSED", Exception = "BusinessNeedRuleViolation NEED_TERMINAL_STATE")]
    public void FN033_02_UTCID08_CloseTwice()
    {
        var need = Published();
        need.Close(1, T0);
        Assert.Equal("NEED_TERMINAL_STATE", Violation(() => need.Close(2, T0)));
    }

    [Fact, UnitCase("FN-033-02", "UTCID09", "N", Pre = "DRAFT post", Input = "Close(version 0)",
        Return = "Status CLOSED (draft may be discarded)")]
    public void FN033_02_UTCID09_CloseDraft()
    {
        var need = Draft();
        need.Close(0, T0);
        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    [Fact, UnitCase("FN-033-02", "UTCID10", "A", Pre = "ACTIVE post whose display ended at T0", Input = "Pause at T0",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_DISPLAY_ENDED")]
    public void FN033_02_UTCID10_PauseAfterDisplayEnded()
        => Assert.Equal("NEED_DISPLAY_ENDED", Violation(() => Published(T0.AddDays(1)).Pause(1, T0.AddDays(1))));

    [Fact, UnitCase("FN-033-02", "UTCID11", "N", Pre = "ACTIVE post expired at T0+1d", Input = "CloseAutomatically(T0+1d)",
        Return = "Status CLOSED")]
    public void FN033_02_UTCID11_AutoClose()
    {
        var need = Published(T0.AddDays(1));
        need.CloseAutomatically(T0.AddDays(1));
        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    [Fact, UnitCase("FN-033-02", "UTCID12", "A", Pre = "ACTIVE post still within its display period", Input = "CloseAutomatically(T0)",
        Return = "Status ACTIVE", Exception = "BusinessNeedRuleViolation NEED_DISPLAY_NOT_ENDED")]
    public void FN033_02_UTCID12_AutoCloseTooEarly()
        => Assert.Equal("NEED_DISPLAY_NOT_ENDED", Violation(() => Published(T0.AddDays(5)).CloseAutomatically(T0)));

    [Fact, UnitCase("FN-033-02", "UTCID13", "B", Pre = "ACTIVE post version 1", Input = "Pause(version 0)",
        Return = "Status ACTIVE", Exception = "BusinessNeedRuleViolation NEED_VERSION_CONFLICT")]
    public void FN033_02_UTCID13_PauseStale()
        => Assert.Equal("NEED_VERSION_CONFLICT", Violation(() => Published().Pause(0, T0)));

    // FN-033-03
    [Fact, UnitCase("FN-033-03", "UTCID05", "A", Pre = "ACTIVE post already showing 30 days ahead", Input = "ChangeExpiry(null) (extend to default)",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_DISPLAY_EXTENSION_NOT_NEEDED")]
    public void FN033_03_UTCID05_ExtensionNotNeeded()
        => Assert.Equal("NEED_DISPLAY_EXTENSION_NOT_NEEDED", Violation(() => Published().ChangeExpiry(1, null, T0)));

    [Fact, UnitCase("FN-033-03", "UTCID06", "N", Pre = "ACTIVE post expiring T0+5d", Input = "ChangeExpiry(null) at T0+1d",
        Return = "ExpiresAt = T0+31d (default 30 days from now)")]
    public void FN033_03_UTCID06_ExtendToDefault()
    {
        var need = Published(T0.AddDays(5));
        need.ChangeExpiry(1, null, T0.AddDays(1));
        Assert.Equal(T0.AddDays(31), need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID07", "N", Pre = "DRAFT post with expiry T0+10d", Input = "ChangeExpiry(null)",
        Return = "ExpiresAt cleared (draft decides at publication)")]
    public void FN033_03_UTCID07_DraftClearsExpiry()
    {
        var need = Draft(T0.AddDays(10));
        need.ChangeExpiry(0, null, T0);
        Assert.Null(need.ExpiresAt);
    }

    [Fact, UnitCase("FN-033-03", "UTCID08", "A", Pre = "Post CLOSED", Input = "ChangeExpiry(T0+10d)",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_TERMINAL_STATE")]
    public void FN033_03_UTCID08_ClosedPost()
    {
        var need = Published();
        need.Close(1, T0);
        Assert.Equal("NEED_TERMINAL_STATE", Violation(() => need.ChangeExpiry(2, T0.AddDays(10), T0)));
    }

    [Fact, UnitCase("FN-033-03", "UTCID09", "B", Pre = "ACTIVE post version 1", Input = "ChangeExpiry with version 5",
        Return = "Unchanged", Exception = "BusinessNeedRuleViolation NEED_VERSION_CONFLICT")]
    public void FN033_03_UTCID09_Stale()
        => Assert.Equal("NEED_VERSION_CONFLICT", Violation(() => Published().ChangeExpiry(5, T0.AddDays(10), T0)));

    [Fact, UnitCase("FN-033-03", "UTCID10", "A", Pre = "Creating a post", Input = "expiresAt = T0-1h (in the past)",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_NEED_EXPIRY")]
    public void FN033_03_UTCID10_CreateWithPastExpiry()
        => Assert.Equal("INVALID_NEED_EXPIRY", Violation(() => Draft(T0.AddHours(-1))));

    [Fact, UnitCase("FN-033-03", "UTCID11", "B", Pre = "PAUSED post expired 1 second ago", Input = "IsDisplayEnded(PAUSED, T0-1s, T0)",
        Return = "true; DRAFT and CLOSED never count as ended")]
    public void FN033_03_UTCID11_PausedEndsToo()
    {
        Assert.True(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.PAUSED, T0.AddSeconds(-1), T0));
        Assert.False(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.DRAFT, T0.AddSeconds(-1), T0));
    }

    [Fact, UnitCase("FN-033-03", "UTCID12", "N", Pre = "ACTIVE post", Input = "Update(..., changeExpiry: true, expiresAt=T0+15d)",
        Return = "ExpiresAt = T0+15d together with the content change")]
    public void FN033_03_UTCID12_UpdateWithExpiry()
    {
        var need = Published();
        need.Update(new BusinessNeedDetails("Tieu de moi", "Mo ta", "BUY"), [_tenant], 1, T0, T0.AddDays(15), changeExpiry: true);
        Assert.Equal(T0.AddDays(15), need.ExpiresAt);
    }

    // FN-042-02
    [Fact, UnitCase("FN-042-02", "UTCID04", "A", Pre = "Request without trusted account", Input = "list units",
        Return = "No data", Exception = "RequestFailure 401 TRUSTED_ACTOR_REQUIRED")]
    public async Task FN042_02_UTCID04_NoActor()
        => Assert.Equal("TRUSTED_ACTOR_REQUIRED", (await Assert.ThrowsAsync<RequestFailure>(() => new MeasurementUnitCatalog(new UnitStore(), new TestActor { AccountId = null }, new FixedClock())
            .ListAsync(null, null, 1, 20, false, default))).Code);
    [Fact, UnitCase("FN-033-01", "UTCID13", "A", Pre = "Description must not contain control characters", Input = "description contains \u0007 (bell)",
        Return = "No post", Exception = "BusinessNeedRuleViolation INVALID_BUSINESS_NEED")]
    public void FN033_01_UTCID13_ControlCharacter()
        => Assert.Equal("INVALID_BUSINESS_NEED", Violation(() => BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta\u0007", "BUY"), [_tenant])));
}
