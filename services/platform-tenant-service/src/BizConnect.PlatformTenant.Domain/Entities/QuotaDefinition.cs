using BizConnect.PlatformTenant.Domain.Common;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class QuotaDefinition
{
    private readonly List<PlanVersionQuota> _planVersions = [];

    private QuotaDefinition()
    {
    }

    private QuotaDefinition(
        Guid quotaId,
        string code,
        string name,
        string unit,
        string? description)
    {
        QuotaId = quotaId;
        Code = code;
        Name = name;
        Unit = unit;
        Description = description;
    }

    public Guid QuotaId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public IReadOnlyCollection<PlanVersionQuota> PlanVersions => _planVersions;

    public static QuotaDefinition Create(
        string? code,
        string? name,
        string? unit,
        string? description) =>
        new(
            Guid.NewGuid(),
            Guard.Required(code, 120, nameof(Code)),
            Guard.Required(name, 150, nameof(Name)),
            Guard.Required(unit, 40, nameof(Unit)),
            Guard.Optional(description));

    public void UpdateMetadata(
        string? name,
        string? unit,
        string? description)
    {
        Name = Guard.Required(name, 150, nameof(Name));
        Unit = Guard.Required(unit, 40, nameof(Unit));
        Description = Guard.Optional(description);
    }
}
