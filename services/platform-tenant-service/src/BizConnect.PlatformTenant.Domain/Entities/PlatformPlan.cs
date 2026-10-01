using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class PlatformPlan
{
    private readonly List<PlanVersion> _versions = [];

    private PlatformPlan()
    {
    }

    private PlatformPlan(
        Guid planId,
        string code,
        string name,
        string? description,
        CatalogStatus status,
        DateTimeOffset createdAt)
    {
        PlanId = planId;
        Code = code;
        Name = name;
        Description = description;
        Status = status;
        CreatedAt = createdAt;
    }

    public Guid PlanId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public CatalogStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<PlanVersion> Versions => _versions;

    public static PlatformPlan Create(
        string? code,
        string? name,
        string? description,
        CatalogStatus status,
        DateTimeOffset createdAt) =>
        new(
            Guid.NewGuid(),
            Guard.Required(code, 80, nameof(Code)),
            Guard.Required(name, 150, nameof(Name)),
            Guard.Optional(description),
            Guard.Defined(status, nameof(Status)),
            createdAt.ToUniversalTime());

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
