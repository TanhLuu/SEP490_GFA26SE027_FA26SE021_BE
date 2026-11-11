using System.Text.RegularExpressions;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class ProductCategoryRules
{
    public static ProductCategory Create(string code, string name, Guid? parentId, int? sortOrder, bool active, DateTimeOffset now)
    {
        var category = new ProductCategory { ProductCategoryId = Guid.NewGuid(), CreatedAt = now };
        category.Set(code, name, parentId, sortOrder, active); category.UpdatedAt = now; return category;
    }
    public static void Update(this ProductCategory category, string code, string name, Guid? parentId, int? sortOrder,
        bool active, long version, DateTimeOffset now)
    {
        if (category.Version != version) throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_VERSION_CONFLICT", true);
        category.Set(code, name, parentId, sortOrder, active); category.Version++; category.UpdatedAt = now;
    }
    public static void ValidateParent(ProductCategory category, ProductCategory? parent, bool hasChildren)
    {
        if (category.ParentId is not null && (parent is null || parent.ParentId is not null || hasChildren))
            throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_INVALID");
    }
    public static void RequireSelectable(ProductCategory category)
    {
        if (category.ParentId is null) throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_NOT_LEAF");
        if (!category.IsActive || category.Parent is not { IsActive: true, ParentId: null })
            throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_INACTIVE", true);
    }
    public static void RequireId(Guid? id)
    {
        if (id is null || id == Guid.Empty) throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_REQUIRED");
    }
    private static void Set(this ProductCategory category, string code, string name, Guid? parentId, int? sortOrder, bool active)
    {
        code = code.Trim(); name = name.Trim();
        if (!Regex.IsMatch(code, "^[A-Z0-9_]{1,50}$", RegexOptions.CultureInvariant) || name.Length is < 1 or > 150 ||
            name.Any(char.IsControl) || (parentId is null ? sortOrder is null or < 0 : sortOrder is not null) ||
            parentId == Guid.Empty || parentId == category.ProductCategoryId)
            throw new BusinessNeedRuleViolation("PRODUCT_CATEGORY_INVALID");
        category.Code = code; category.Name = name; category.ParentId = parentId;
        category.SortOrder = sortOrder; category.IsActive = active;
    }
}
