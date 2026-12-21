using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.CreateBusinessNeed;

/// <summary>
/// A business owner creates a draft post for eligible associations, using an active selectable leaf category
/// and valid trade references; invalid scopes, category, unit, expiry or trade terms leave no post behind.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private Task<BusinessNeedView> Create(BusinessNeedDetails? details = null, IReadOnlyCollection<Guid>? scopes = null,
        DateTimeOffset? expiresAt = null, Guid? company = null) =>
        new CreateBusinessNeedCommandHandler(_w.Actor, _w.Needs, _w.Work, _w.Clock)
            .Handle(new CreateBusinessNeedCommand(company ?? _w.A, details ?? Carton, scopes ?? [_w.Tenant], expiresAt), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerCreatesNormalizedDraftWithSelectableCategory()
    {
        var view = await Create(scopes: [_w.Tenant, _w.Tenant]);

        var saved = Assert.Single(_w.Needs.Needs);
        Assert.Equal(("DRAFT", _w.A, _w.Actor.AccountId), (view.Status, view.CompanyId, view.CreatedByAccountId));
        Assert.Equal([_w.Tenant], view.AssociationScopeTenantIds);
        Assert.Null(saved.PublishedAt);
        Assert.Equal(0, view.Version);
        Assert.Equal(("FOOD_COFFEE", "Cà phê"), (saved.ProductCategory?.Code, saved.ProductCategory?.Name));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExpiryAtOrBeforeNowIsRejected()
    {
        await Expect.Failure(() => Create(expiresAt: TestData.T0), "INVALID_NEED_EXPIRY", 400);

        Assert.Empty(_w.Needs.Needs);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RootCategoryIsNotSelectable()
    {
        var details = Carton with { ProductCategoryId = TestData.ProductCategoryParentId };
        _w.Needs.Categories[TestData.ProductCategoryParentId] = new ProductCategory
        {
            ProductCategoryId = TestData.ProductCategoryParentId, Code = "FOOD", Name = "Nông sản và thực phẩm", IsActive = true
        };

        await Expect.Failure(() => Create(details), "PRODUCT_CATEGORY_NOT_LEAF", 400);

        Assert.Empty(_w.Needs.Needs);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StandardMeasurementUnitCannotBeDeclaredAsPackaging()
    {
        var kilogram = MeasurementUnitRules.Create("Kg", true, TestData.T0);
        var ton = MeasurementUnitRules.Create("Tấn", true, TestData.T0, kilogram.MeasurementUnitId, 1000m);
        var box = MeasurementUnitRules.Create("Thùng", true, TestData.T0);
        _w.Needs.Units[kilogram.MeasurementUnitId] = kilogram;
        _w.Needs.Units[ton.MeasurementUnitId] = ton;
        _w.Needs.Units[box.MeasurementUnitId] = box;
        var details = Carton with { Trade = new(Quantity: 2, UnitId: ton.MeasurementUnitId, PackContentQuantity: 10, PackContentUnitId: box.MeasurementUnitId) };

        await Expect.Failure(() => Create(details), "NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT", 400);

        Assert.Empty(_w.Needs.Needs);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvalidTradeTermsAreRejectedByDomainPolicy()
    {
        var details = Carton with { Trade = new(Price: -1) };

        await Expect.Failure(() => Create(details), "INVALID_NEED_PRICE", 400);

        Assert.Empty(_w.Needs.Needs);
    }
}
