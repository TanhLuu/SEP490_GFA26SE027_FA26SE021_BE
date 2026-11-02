using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class SubscriptionBillingClient(PlatformMachineClient billing) : ISubscriptionBillingClient
{
    public Task<JsonElement> SendAsync(HttpMethod method, string path, Guid tenant, string scopes, object? body, CancellationToken ct) => billing.SendAsync("Billing", method, path, tenant, scopes, body, ct);
}
