

using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class QuotaDefinitionRules
{
    private static QuotaDefinition New(
        Guid quotaId,
        string code,
        string name,
        string unit,
        string? description)
    {
        var created = new QuotaDefinition();
        created.InitializeNew(quotaId, code, name, unit, description);
        return created;
    }
    private static void InitializeNew(this QuotaDefinition quotaDefinition, 
        Guid quotaId,
        string code,
        string name,
        string unit,
        string? description)
    {
        quotaDefinition.QuotaId = quotaId;
        quotaDefinition.Code = code;
        quotaDefinition.Name = name;
        quotaDefinition.Unit = unit;
        quotaDefinition.Description = description;
    }
    public static QuotaDefinition Create(
        string? code,
        string? name,
        string? unit,
        string? description) =>
        New(
            Guid.NewGuid(),
            Guard.Required(code, 120, nameof(QuotaDefinition.Code)),
            Guard.Required(name, 150, nameof(QuotaDefinition.Name)),
            Guard.Required(unit, 40, nameof(QuotaDefinition.Unit)),
            Guard.Optional(description));
    public static void UpdateMetadata(this QuotaDefinition quotaDefinition, 
        string? name,
        string? unit,
        string? description)
    {
        quotaDefinition.Name = Guard.Required(name, 150, nameof(quotaDefinition.Name));
        quotaDefinition.Unit = Guard.Required(unit, 40, nameof(quotaDefinition.Unit));
        quotaDefinition.Description = Guard.Optional(description);
    }
}
