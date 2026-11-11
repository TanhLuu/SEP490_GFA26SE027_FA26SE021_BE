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
    [Fact, UnitCase("FN-064-01", "UTCID03", "A", Pre = "Root has children", Input = "Reparent root as a leaf", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID03_GroupWithChildrenCannotBecomeLeaf()
    { var parent = Root(); Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.ValidateParent(Leaf(parent), parent, true))); }
    [Fact, UnitCase("FN-064-01", "UTCID04", "A", Pre = "Root", Input = "Set parent to itself", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID04_SelfParentRejected()
    { var root = Root(); Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => root.Update("FOOD", "Food", root.ProductCategoryId, 0, true, 0, TestData.T0))); }
    [Fact, UnitCase("FN-064-01", "UTCID05", "A", Pre = "Existing root version 0", Input = "Update with version 1", Return = "Unchanged", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_VERSION_CONFLICT", Log = "None")]
    public void FN064_01_UTCID05_StaleUpdateRejected()
    { var root = Root(); Assert.Equal("PRODUCT_CATEGORY_VERSION_CONFLICT", Error(() => root.Update("OTHER", "Other", null, 0, false, 1, TestData.T0))); Assert.Equal("FOOD", root.Code); }
    [Fact, UnitCase("FN-064-01", "UTCID06", "B", Pre = "Code maximum 50", Input = "Code length 50", Return = "Accepted", Exception = "None", Log = "None")]
    public void FN064_01_UTCID06_CodeAtLimit() => Assert.Equal(50, ProductCategoryRules.Create(new string('C', 50), "Name", null, 0, true, TestData.T0).Code.Length);
    [Fact, UnitCase("FN-064-01", "UTCID07", "B", Pre = "Code maximum 50", Input = "Code length 51", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID07_CodeAboveLimit() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create(new string('C', 51), "Name", null, 0, true, TestData.T0)));
    [Fact, UnitCase("FN-064-01", "UTCID08", "B", Pre = "Name maximum 150", Input = "Name length 150", Return = "Accepted", Exception = "None", Log = "None")]
    public void FN064_01_UTCID08_NameAtLimit() => Assert.Equal(150, ProductCategoryRules.Create("FOOD", new string('N', 150), null, 0, true, TestData.T0).Name.Length);
    [Fact, UnitCase("FN-064-01", "UTCID09", "B", Pre = "Name maximum 150", Input = "Name length 151", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID09_NameAboveLimit() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create("FOOD", new string('N', 151), null, 0, true, TestData.T0)));
    [Fact, UnitCase("FN-064-01", "UTCID10", "A", Pre = "New category", Input = "Lowercase code with a dash", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID10_InvalidCode() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create("food-coffee", "Coffee", null, 0, true, TestData.T0)));
    [Fact, UnitCase("FN-064-01", "UTCID11", "B", Pre = "Nonnegative order", Input = "SortOrder = -1", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID11_NegativeOrder() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create("FOOD", "Food", null, -1, true, TestData.T0)));
    [Fact, UnitCase("FN-064-01", "UTCID12", "B", Pre = "Nonempty name", Input = "Whitespace name", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INVALID", Log = "None")]
    public void FN064_01_UTCID12_EmptyName() => Assert.Equal("PRODUCT_CATEGORY_INVALID", Error(() => ProductCategoryRules.Create("FOOD", "  ", null, 0, true, TestData.T0)));

    [Fact, UnitCase("FN-064-02", "UTCID01", "A", Pre = "Root category", Input = "Select root for a post", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_NOT_LEAF", Log = "None")]
    public void FN064_02_UTCID01_RootNotSelectable() => Assert.Equal("PRODUCT_CATEGORY_NOT_LEAF", Error(() => ProductCategoryRules.RequireSelectable(Root())));
    [Fact, UnitCase("FN-064-02", "UTCID02", "A", Pre = "Leaf active, group inactive", Input = "Select leaf", Return = "Rejected; stored category remains unchanged", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INACTIVE", Log = "None")]
    public void FN064_02_UTCID02_DisabledGroupBlocksLeaf()
    { var root = Root(); var leaf = Leaf(root); root.IsActive = false; Assert.Equal("PRODUCT_CATEGORY_INACTIVE", Error(() => ProductCategoryRules.RequireSelectable(leaf))); Assert.True(leaf.IsActive); }
    [Fact, UnitCase("FN-064-02", "UTCID03", "A", Pre = "Inactive leaf, active group", Input = "Select leaf", Return = "Rejected", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_INACTIVE", Log = "None")]
    public void FN064_02_UTCID03_DisabledLeafNotSelectable()
    { var leaf = Leaf(Root()); leaf.IsActive = false; Assert.Equal("PRODUCT_CATEGORY_INACTIVE", Error(() => ProductCategoryRules.RequireSelectable(leaf))); }
    [Fact, UnitCase("FN-064-02", "UTCID04", "A", Pre = "Legacy post", Input = "No category selected", Return = "Selection required", Exception = "BusinessNeedRuleViolation PRODUCT_CATEGORY_REQUIRED", Log = "None")]
    public void FN064_02_UTCID04_MissingSelection() => Assert.Equal("PRODUCT_CATEGORY_REQUIRED", Error(() => ProductCategoryRules.RequireId(null)));
}
