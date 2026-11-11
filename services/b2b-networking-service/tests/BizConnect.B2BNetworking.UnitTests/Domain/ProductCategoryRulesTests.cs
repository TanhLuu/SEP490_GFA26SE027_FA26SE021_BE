using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Domain;

// FN-064-01 Manage shared product categories (proposed function).
public sealed class ProductCategoryRulesTests
{
    private static ProductCategory Root() => ProductCategoryRules.Create("FOOD", "Food", null, 0, true, TestData.T0);
    private static string Error(Action action) => Assert.Throws<BusinessNeedRuleViolation>(action).Message;
    private static ProductCategory Leaf(ProductCategory parent) => new() { ProductCategoryId = Guid.NewGuid(), ParentId = parent.ProductCategoryId, Parent = parent, Code = "COFFEE", Name = "Coffee" };

    [Fact, UnitCase("FN-064-01", "UTCID01", "N", Pre = "No category", Input = "Trimmed root and valid leaf", Return = "Two levels, leaf selectable", Exception = "None", Log = "None")]
    public void FN064_01_UTCID01_CreatesTwoLevels()
    {
        var root = Root(); var leaf = Leaf(root);
        ProductCategoryRules.ValidateParent(leaf, root, false); ProductCategoryRules.RequireSelectable(leaf);
        Assert.Equal("FOOD", root.Code); Assert.Null(root.ParentId); Assert.Equal(root.ProductCategoryId, leaf.ParentId);
    }
    [Fact, UnitCase("FN-064-01", "UTCID02", "A", Pre = "Root with a leaf", Input = "Attach a third level", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID02_ThirdLevelRejected()
    { var leaf = Leaf(Root()); Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.ValidateParent(Leaf(leaf), leaf, false))); }
    [Fact, UnitCase("FN-064-01", "UTCID03", "B", Pre = "Code maximum 50", Input = "Code length 51", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID03_CodeAboveLimit() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create(new string('C', 51), "Name", null, 0, true, TestData.T0)));
    [Fact, UnitCase("FN-064-02", "UTCID02", "A", Pre = "Root category", Input = "Select root for a post", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_NOT_LEAF", Log = "None")]
    public void FN064_02_UTCID02_RootNotSelectable() => Assert.Equal("PRODUCT_CATEGORY_NOT_LEAF", Error(() => ProductCategoryRules.RequireSelectable(Root())));

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, -1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, -1)]
    public void SortOrderMustBelongOnlyToRoot(bool leaf, int? order) =>
        Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create("CODE", "Name", leaf ? Guid.NewGuid() : null, order, true, TestData.T0)));

    [Fact]
    public void ChangingLevelsRequiresMatchingSortOrder()
    {
        var root = Root(); var parent = Root();
        Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => root.Update(root.Code, root.Name, parent.ProductCategoryId, 0, true, 0, TestData.T0)));
        root.Update(root.Code, root.Name, parent.ProductCategoryId, null, true, 0, TestData.T0);
        Assert.Null(root.SortOrder);
        Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => root.Update(root.Code, root.Name, null, null, true, 1, TestData.T0)));
        root.Update(root.Code, root.Name, null, 1, true, 1, TestData.T0);
        Assert.Null(root.ParentId); Assert.Equal(1, root.SortOrder);
    }
}
