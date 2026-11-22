
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class PlatformPlanRules
{
    private static PlatformPlan New(
        Guid planId,
        string code,
        string name,
        string? description,
        CatalogStatus status,
        DateTimeOffset createdAt)
    {
        var created = new PlatformPlan();
        created.InitializeNew(planId, code, name, description, status, createdAt);
        return created;
    }
    private static void InitializeNew(this PlatformPlan platformPlan, 
        Guid planId,
        string code,
        string name,
        string? description,
        CatalogStatus status,
        DateTimeOffset createdAt)
    {
        platformPlan.PlanId = planId;
        platformPlan.Code = code;
        platformPlan.Name = name;
        platformPlan.Description = description;
        platformPlan.Status = status;
        platformPlan.CreatedAt = createdAt;
    }
    public static PlatformPlan Create(
        string? code,
        string? name,
        string? description,
        CatalogStatus status,
        DateTimeOffset createdAt) =>
        New(
            Guid.NewGuid(),
            Guard.Required(code, 80, nameof(PlatformPlan.Code)),
            Guard.Required(name, 150, nameof(PlatformPlan.Name)),
            Guard.Optional(description),
            Guard.Defined(status, nameof(PlatformPlan.Status)),
            createdAt.ToUniversalTime());
    public static void UpdateMetadata(this PlatformPlan platformPlan, 
        string? name,
        string? description,
        CatalogStatus status)
    {
        platformPlan.Name = Guard.Required(name, 150, nameof(platformPlan.Name));
        platformPlan.Description = Guard.Optional(description);
        platformPlan.Status = Guard.Defined(status, nameof(platformPlan.Status));
    }
}
