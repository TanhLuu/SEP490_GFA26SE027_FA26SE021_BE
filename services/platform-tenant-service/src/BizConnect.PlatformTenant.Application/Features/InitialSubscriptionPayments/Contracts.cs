using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
public interface IInitialPaymentStore
{
    Task<AssociationRegistration?> RegistrationAsync(Guid id, Guid account, CancellationToken ct);
    Task<TenantSubscription?> InitialAsync(Guid tenant, Guid? subscription, CancellationToken ct);
    Task<TenantStatus> StatusAsync(Guid tenant, CancellationToken ct);
}

public interface ISubscriptionBillingClient
{
    Task<JsonElement> SendAsync(HttpMethod method, string path, Guid tenant, string scopes, object? body, CancellationToken ct);
}
