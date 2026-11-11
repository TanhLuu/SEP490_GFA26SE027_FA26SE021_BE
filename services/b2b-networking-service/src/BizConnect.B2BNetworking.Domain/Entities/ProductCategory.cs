namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class ProductCategory
{
    public Guid ProductCategoryId { get; set; }
    public Guid? ParentId { get; set; }
    public ProductCategory? Parent { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int? SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
