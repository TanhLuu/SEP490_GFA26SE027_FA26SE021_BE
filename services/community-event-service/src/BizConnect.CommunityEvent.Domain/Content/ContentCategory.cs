namespace BizConnect.CommunityEvent.Domain.Content;

public sealed class ContentCategory
{
    private ContentCategory() { }
    public Guid CategoryId { get; private set; }
    public Guid TenantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public string Status { get; private set; } = "ACTIVE";
    public DateTimeOffset CreatedAt { get; private set; }

    public static ContentCategory Create(Guid tenantId, string name, string? description, DateTimeOffset now)
    {
        ContentRules.Id(tenantId);
        var category = new ContentCategory { CategoryId = Guid.NewGuid(), TenantId = tenantId, CreatedAt = now.ToUniversalTime() };
        category.Update(name, description);
        return category;
    }

    public void Update(string name, string? description)
    {
        ContentRules.Text(name, 150);
        Name = name;
        Description = description;
    }

    public void Deactivate() => Status = "INACTIVE";

    public void EnsureAssignable(Guid tenantId)
    {
        if (TenantId != tenantId || Status != "ACTIVE")
            throw new ArgumentException("Category is not assignable.");
    }
}
