using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
public interface IInitialPaymentStore
{
    Task<AssociationRegistration?> RegistrationAsync(Guid id, Guid account, CancellationToken ct);
    Task<TenantSubscription?> InitialAsync(Guid tenant, Guid? subscription, CancellationToken ct);
    Task<TenantStatus> StatusAsync(Guid tenant, CancellationToken ct);
}

public interface ISubscriptionBillingClient
{
    Task<JsonElement> GetInvoiceAsync(Guid tenant, Guid subscription, CancellationToken ct);
    Task<JsonElement> CreatePaymentAsync(Guid tenant, Guid subscription, InitialPaymentRequest request, CancellationToken ct);
    Task<JsonElement> RefreshPaymentAsync(Guid tenant, Guid subscription, Guid intent, CancellationToken ct);
}

public sealed record InitialPaymentRequest(Guid ClientRequestId, string? ReturnOrigin, string? ReturnPath, Guid RegistrationId);
