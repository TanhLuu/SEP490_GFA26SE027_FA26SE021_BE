using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands;

public sealed class BusinessNeedCommandTests
{
    private readonly NetworkWorld _w = new();
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY");

    private Task<BusinessNeedView> Create() =>
        new CreateBusinessNeedCommandHandler(_w.Actor, _w.Needs, _w.Work, _w.Clock, _w.NeedActions()).Handle(new CreateBusinessNeedCommand(_w.A, Carton, [_w.Tenant]), default);

    private BusinessNeed Draft()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Activate(Guid id) =>
        new ActivateBusinessNeedCommandHandler(_w.NeedActions()).Handle(new ActivateBusinessNeedCommand(_w.A, id, 0), default);

    // FN-033-01 Compose and edit BUY/SELL posts
    [Fact, UnitCase("FN-033-01", "UTCID07", "N", Pre = "Owner of active company A, member of T1", Input = "new BUY post for T1", Return = "Post saved as DRAFT; Created event")]
    public async Task FN033_01_UTCID07_CreatesDraftPost()
    {
        var view = await Create();

        Assert.Equal("DRAFT", view.Status);
        Assert.Single(_w.Needs.Needs);
        Assert.Contains("BizConnect.B2BNetworking.BusinessNeedCreated.v1", _w.Outbox.Types);
    }

    [Fact, UnitCase("FN-033-01", "UTCID08", "A", Pre = "A is no longer an eligible member of T1", Input = "new post for T1", Return = "Nothing saved",
        Exception = "RequestFailure 403 ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED")]
    public async Task FN033_01_UTCID08_ScopeMustBeEligible()
    {
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(Create, "ELIGIBLE_SCOPE_MEMBERSHIP_REQUIRED");
        Assert.Empty(_w.Needs.Needs);
    }

    [Fact, UnitCase("FN-033-01", "UTCID09", "A", Pre = "Company A suspended", Input = "new post", Return = "Nothing saved", Exception = "RequestFailure 403 ACTIVE_COMPANY_PROJECTION_REQUIRED")]
    public Task FN033_01_UTCID09_SuspendedCompanyCannotPost()
    {
        _w.Needs.CompanyActive = false;
        return Expect.Failure(Create, "ACTIVE_COMPANY_PROJECTION_REQUIRED");
    }

    // FN-033-02 Publish, pause and close posts
    [Fact, UnitCase("FN-033-02", "UTCID05", "N", Pre = "DRAFT post; package allows more active posts", Input = "publish", Return = "ACTIVE; 1 active-post quota used")]
    public async Task FN033_02_UTCID05_PublishesPost()
    {
        var view = await Activate(Draft().BusinessNeedId);

        Assert.Equal("ACTIVE", view.Status);
        Assert.Equal(1, _w.Benefits.Consumed);
    }

    [Fact, UnitCase("FN-033-02", "UTCID06", "A", Pre = "Active-post quota of the package used up", Input = "publish", Return = "Still DRAFT", Exception = "RequestFailure 403 MEMBERSHIP_BENEFIT_LIMIT_REACHED")]
    public async Task FN033_02_UTCID06_QuotaLimitsActivePosts()
    {
        var need = Draft();
        _w.Benefits.Allowed = false;

        await Expect.Failure(() => Activate(need.BusinessNeedId), "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
    }

    [Fact, UnitCase("FN-033-02", "UTCID07", "N", Pre = "ACTIVE post (version 1)", Input = "pause", Return = "PAUSED")]
    public async Task FN033_02_UTCID07_PausesPost()
    {
        var need = Draft();
        need.Activate(0, TestData.T0);

        var view = await new PauseBusinessNeedCommandHandler(_w.NeedActions()).Handle(new PauseBusinessNeedCommand(_w.A, need.BusinessNeedId, 1), default);

        Assert.Equal("PAUSED", view.Status);
    }

    [Fact, UnitCase("FN-033-02", "UTCID08", "A", Pre = "Owner of A", Input = "publish an unknown post", Return = "No data", Exception = "RequestFailure 404 BUSINESS_NEED_NOT_FOUND")]
    public Task FN033_02_UTCID08_UnknownPost() => Expect.Failure(() => Activate(Guid.NewGuid()), "BUSINESS_NEED_NOT_FOUND");
}
