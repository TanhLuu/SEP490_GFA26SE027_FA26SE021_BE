using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class FeatureDefinition
{
    private readonly List<PlanVersionFeature> _planVersions = [];

    private FeatureDefinition()
    {
    }

    private FeatureDefinition(
        Guid featureId,
        string code,
        string name,
        string? description,
        CatalogStatus status)
    {
        FeatureId = featureId;
        Code = code;
        Name = name;
        Description = description;
        Status = status;
    }

    public Guid FeatureId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public CatalogStatus Status { get; private set; }

    public IReadOnlyCollection<PlanVersionFeature> PlanVersions => _planVersions;

    public static FeatureDefinition Create(
        string? code,
        string? name,
        string? description,
        CatalogStatus status) =>
        new(
            Guid.NewGuid(),
            Guard.Required(code, 120, nameof(Code)),
            Guard.Required(name, 150, nameof(Name)),
            Guard.Optional(description),
            Guard.Defined(status, nameof(Status)));

    public void UpdateMetadata(
        string? name,
        string? description,
        CatalogStatus status)
    {
        Name = Guard.Required(name, 150, nameof(Name));
        Description = Guard.Optional(description);
        Status = Guard.Defined(status, nameof(Status));
    }
}
