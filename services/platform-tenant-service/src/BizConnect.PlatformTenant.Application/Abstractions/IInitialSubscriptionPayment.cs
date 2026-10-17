using System.Text.Json;
namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IInitialSubscriptionPayment
{
    Task<JsonElement> GetInvoiceAsync(Guid registrationId, CancellationToken ct);
    Task<JsonElement> CreateIntentAsync(Guid registrationId, Guid clientRequestId, CancellationToken ct, string? returnOrigin = null);
    Task<JsonElement> RefreshIntentAsync(Guid registrationId, Guid intentId, CancellationToken ct);
}
