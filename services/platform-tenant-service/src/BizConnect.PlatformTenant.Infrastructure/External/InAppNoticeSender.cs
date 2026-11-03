using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Posts in-app notifications to the Notification service with the platform delivery credential.</summary>
public sealed class InAppNoticeSender(IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment) : IInAppNoticeSender
{
    public bool IsConfigured() => Destination() is not null;

    public async Task SendAsync(InAppNotice notice, CancellationToken ct)
    {
        var address = Destination() ?? throw new InvalidOperationException("Support notification destination is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/internal/notifications/in-app"));
        request.Headers.Add("X-Platform-Delivery-KeyId", config["NotificationSupport:KeyId"]);
        request.Headers.Add("X-Platform-Delivery-Credential", config["NotificationSupport:Credential"]);
        request.Content = JsonContent.Create(notice);
        using var response = await clients.CreateClient("SupportNotifications").SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException();
    }

    private Uri? Destination()
    {
        if (!Uri.TryCreate(config["NotificationSupport:BaseUrl"], UriKind.Absolute, out var address))
            return null;
        if (address.Scheme != "https" && !(environment.IsDevelopment() && address.Scheme == "http" && address.IsLoopback))
            throw new InvalidOperationException("Support notification destination must use HTTPS.");
        if (!string.IsNullOrEmpty(address.UserInfo) || address.Query.Length > 0 || address.Fragment.Length > 0)
            throw new InvalidOperationException("Invalid support notification destination.");
        if (!string.Equals(address.Authority, config["NotificationSupport:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Support notification authority is not allowed.");
        return address;
    }
}
