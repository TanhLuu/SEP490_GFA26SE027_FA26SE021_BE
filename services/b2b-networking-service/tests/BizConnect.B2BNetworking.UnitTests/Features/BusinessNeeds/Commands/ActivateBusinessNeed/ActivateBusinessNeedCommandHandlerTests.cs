using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.ActivateBusinessNeed;

/// <summary>
/// Publishing a draft (or paused post) checks version, active company, selectable leaf category, active scopes,
/// delivery window and positive allowance quota. Activation consumes one allowance and registers active references.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ActivateBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Draft(IReadOnlyCollection<Guid>? scopes = null)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, scopes ?? [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Activate(BusinessNeed need, long? version = null) =>
        new ActivateBusinessNeedCommandHandler(_w.NeedActions())
            .Handle(new ActivateBusinessNeedCommand(_w.A, need.BusinessNeedId, version ?? need.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DraftIsPublishedWithDefaultExpiryAndAllowance()
    {
        var need = Draft();
        var reference = Guid.NewGuid();
        _w.Needs.ActiveReferenceIds.Add(reference);

        var view = await Activate(need);

        Assert.Equal("ACTIVE", view.Status);
        Assert.Equal(TestData.T0, need.PublishedAt);
        Assert.Equal(TestData.T0.AddDays(BusinessNeedRules.DefaultLifetimeDays), view.ExpiresAt);
        Assert.Equal(1L, view.Version);
        var consumed = Assert.Single(_w.Benefits.ConsumeRequests);
        Assert.Equal((_w.Tenant, _w.A, "B2B_ACTIVE_BUSINESS_NEED", 1L, $"need:{need.BusinessNeedId:N}:0:{_w.Tenant:N}", need.BusinessNeedId.ToString("N")),
            (consumed.TenantId, consumed.CompanyId, consumed.BenefitCode, consumed.Quantity, consumed.IdempotencyKey, consumed.SourceReference));
        Assert.Contains(_w.Benefits.Registered, x => x.Tenant == _w.Tenant && x.Company == _w.A &&
            x.References.SequenceEqual(new[] { reference.ToString("N") }));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExhaustedAllowanceLeavesDraftUnchanged()
    {
        var need = Draft();
        _w.Benefits.Allowed = false;

        await Expect.Failure(() => Activate(need), "MEMBERSHIP_BENEFIT_LIMIT_REACHED", 403);

        Assert.Equal((BusinessNeedStatus.DRAFT, 0L), (need.Status, need.Version));
        Assert.Null(need.PublishedAt);
        Assert.Equal(0, _w.Benefits.Consumed);
        Assert.Single(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InactiveCategoryPreventsPublicationAndCompensatesReservation()
    {
        var need = Draft();
        _w.Needs.Categories[TestData.ProductCategoryId].IsActive = false;

        await Expect.Failure(() => Activate(need), "PRODUCT_CATEGORY_INACTIVE", 409);

        Assert.Equal((BusinessNeedStatus.DRAFT, 0L), (need.Status, need.Version));
        Assert.Single(_w.Benefits.Released);
        Assert.StartsWith("compensate:", _w.Benefits.Released[0].IdempotencyKey);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OtherOwnerCannotActivatePost()
    {
        var need = Draft();
        _w.Actor = TestActor.Owner(_w.B);

        await Expect.Failure(() => Activate(need), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
    }
}
