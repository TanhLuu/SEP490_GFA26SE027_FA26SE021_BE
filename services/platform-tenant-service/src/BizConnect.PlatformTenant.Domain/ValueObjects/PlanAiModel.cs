namespace BizConnect.PlatformTenant.Domain.ValueObjects;

// External AI catalog identity. Order in the enclosing array is the priority.
public sealed record PlanAiModel(string ProviderCode, string ModelCode);
