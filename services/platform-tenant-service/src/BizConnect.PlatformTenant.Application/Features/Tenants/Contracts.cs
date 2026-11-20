namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantNameResponse(Guid TenantId, string DisplayName);
public sealed record TenantListItem(Guid TenantId, string TenantCode, string LegalName, BizConnect.PlatformTenant.Domain.Enums.TenantStatus Status);

public sealed class CreateManagedTenantRequest
{
    public Guid ClientRequestId { get; init; }
    public string LegalName { get; init; } = "";
    public string? ShortName { get; init; }
    public string ContactEmail { get; init; } = "";
    public string? ContactPhone { get; init; }
    public string? AddressText { get; init; }
    public string AdministratorEmail { get; init; } = "";
    public string AdministratorName { get; init; } = "";
}

public sealed record ManagedTenantCreated(Guid TenantId, Guid RegistrationId, Guid AdministratorAccountId, bool EmailAccepted);
public sealed record SelectInitialPlanRequest(Guid PlanVersionId);
