
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class FeatureDefinitionRules
{
    private static FeatureDefinition New(
        Guid featureId,
        string code,
        string name,
        string? description,
        CatalogStatus status)
    {
        var created = new FeatureDefinition();
        created.InitializeNew(featureId, code, name, description, status);
        return created;
    }
    private static void InitializeNew(this FeatureDefinition featureDefinition, 
        Guid featureId,
        string code,
        string name,
        string? description,
        CatalogStatus status)
    {
        featureDefinition.FeatureId = featureId;
        featureDefinition.Code = code;
        featureDefinition.Name = name;
        featureDefinition.Description = description;
        featureDefinition.Status = status;
    }
    public static FeatureDefinition Create(
        string? code,
        string? name,
        string? description,
        CatalogStatus status) =>
        New(
            Guid.NewGuid(),
            Guard.Required(code, 120, nameof(FeatureDefinition.Code)),
            Guard.Required(name, 150, nameof(FeatureDefinition.Name)),
            Guard.Optional(description),
            Guard.Defined(status, nameof(FeatureDefinition.Status)));
    public static void UpdateMetadata(this FeatureDefinition featureDefinition, 
        string? name,
        string? description,
        CatalogStatus status)
    {
        featureDefinition.Name = Guard.Required(name, 150, nameof(featureDefinition.Name));
        featureDefinition.Description = Guard.Optional(description);
        featureDefinition.Status = Guard.Defined(status, nameof(featureDefinition.Status));
    }
}
