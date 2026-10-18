using System.Text.Json;
namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IInitialSubscriptionPayment
{
    Task<JsonElement> GetInvoiceAsync(Guid registrationId, CancellationToken ct);
    Task<JsonElement> CreateIntentAsync(Guid registrationId, Guid clientRequestId, CancellationToken ct, string? returnOrigin = null, string? returnPath = null);
    Task CancelAsync(Guid registrationId, Guid subscriptionId, CancellationToken ct);
    Task<JsonElement> RefreshIntentAsync(Guid registrationId, Guid intentId, CancellationToken ct);
}
