using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Entities;

public sealed class ProductService
{
    public Guid ProductServiceId { get; set; }
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? CategoryText { get; set; }
    public VisibilityLevel VisibilityLevel { get; set; }
    public ProfileItemStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
