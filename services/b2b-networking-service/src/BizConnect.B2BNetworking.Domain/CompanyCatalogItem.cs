namespace BizConnect.B2BNetworking.Domain;

public sealed class CompanyCatalogItem
{
    public Guid CatalogItemId { get; private set; }
    public Guid CompanyId { get; private set; }
    public CatalogItemKind Kind { get; private set; } = CatalogItemKind.PRODUCT;
    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal? Price { get; private set; }
    public Guid? UnitId { get; private set; }
    public MeasurementUnit? Unit { get; private set; }
    public CatalogItemStatus Status { get; private set; } = CatalogItemStatus.ACTIVE;
    public long Version { get; private set; } = 1;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static CompanyCatalogItem Create(Guid companyId, string kind, string name,
        string? description, decimal? price, Guid? unitId, DateTimeOffset now)
    {
        if (companyId == Guid.Empty) throw new BusinessNeedRuleViolation("INVALID_COMPANY");
        var item = new CompanyCatalogItem { CatalogItemId = Guid.NewGuid(), CompanyId = companyId, CreatedAt = now };
        item.Set(kind, name, description, price, unitId);
        item.UpdatedAt = now;
        return item;
    }

    public void Update(string kind, string name, string? description, decimal? price,
        Guid? unitId, string status, long expectedVersion, DateTimeOffset now)
    {
        if (Version != expectedVersion) throw new BusinessNeedRuleViolation("CATALOG_VERSION_CONFLICT", true);
        if (!DomainEnum.TryParse<CatalogItemStatus>(status, out var parsed)) throw new BusinessNeedRuleViolation("INVALID_CATALOG_STATUS");
        Set(kind, name, description, price, unitId);
        Status = parsed;
        Version++;
        UpdatedAt = now;
    }

    private void Set(string kind, string name, string? description, decimal? price, Guid? unitId)
    {
        name = name?.Trim() ?? "";
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (!DomainEnum.TryParse<CatalogItemKind>(kind, out var parsedKind) || name.Length is < 1 or > 160 || name.Any(char.IsControl) ||
            description?.Length > 4000 || description?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true ||
            price is < 0 or > 9999999999999999.99m || price is { } value && decimal.Round(value, 2) != value || unitId == Guid.Empty)
            throw new BusinessNeedRuleViolation("INVALID_CATALOG_ITEM");
        Kind = parsedKind; Name = name; Description = description; Price = price; UnitId = unitId;
    }
}
