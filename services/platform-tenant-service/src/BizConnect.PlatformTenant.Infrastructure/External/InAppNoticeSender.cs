using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.Http;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Posts in-app notifications to the Notification service with a short-lived platform machine token (scope
/// <c>notification.in-app.deliver</c>). A notice for one association is bound to it; a notice for platform administrators
/// is not bound to any association.</summary>
public sealed class InAppNoticeSender(IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, PlatformMachineClient machine) : IInAppNoticeSender
{
    public const string Scope = "notification.in-app.deliver";

    public bool IsConfigured() => Destination() is not null;

    public async Task SendAsync(InAppNotice notice, CancellationToken ct)
    {
        var address = Destination() ?? throw new InvalidOperationException("Support notification destination is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "api/internal/notifications/in-app"));
        var token = notice.TenantId is { } tenant
            ? await machine.CreateTokenAsync("Notification", tenant, Scope, ct)
            : await machine.CreatePlatformTokenAsync("Notification", Scope, ct);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(notice);
        using var response = await clients.CreateClient("SupportNotifications").SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException();
    }

    private Uri? Destination()
    {
        if (!TrustedEndpoint.TryResolve(config["NotificationSupport:BaseUrl"], config["NotificationSupport:AllowedAuthority"], new TrustedEndpointOptions
            {
                RequireRootPath = false,
                AllowLocalHttp = true,
                IsDevelopment = environment.IsDevelopment()
            }, out var address, out var failure))
        {
            if (failure == TrustedEndpointFailure.NotAbsoluteUri)
                return null;
            if (failure == TrustedEndpointFailure.Scheme)
                throw new InvalidOperationException("Support notification destination must use HTTPS.");
            if (failure == TrustedEndpointFailure.Authority)
                throw new InvalidOperationException("Support notification authority is not allowed.");
            throw new InvalidOperationException("Invalid support notification destination.");
        }
        return address;
    }
}
