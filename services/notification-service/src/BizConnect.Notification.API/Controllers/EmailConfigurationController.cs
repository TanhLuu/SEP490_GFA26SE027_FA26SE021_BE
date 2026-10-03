using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/admin/email-configuration"), Authorize(Policy = NotificationAuthentication.AdminPolicy)]
public sealed class EmailConfigurationController(INotificationAdministration administration) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]
    public Task<ConfigurationState> Get(CancellationToken ct) => administration.GetConfiguration(ct);
    [HttpGet("providers")]
    public Task<ProviderView[]> Providers(CancellationToken ct) => administration.GetProviders(ct);
    [HttpPut]
    public Task<EmailConfigurationView> Save(SaveEmailConfiguration request, CancellationToken ct) => administration.SaveConfiguration(request, Actor, ct);
    [HttpPost("activate")]
    public Task<EmailConfigurationView> Activate(ConfigurationVersion request, CancellationToken ct) => administration.SetConfigurationActive(request, Actor, true, ct);
    [HttpPost("deactivate")]
    public Task<EmailConfigurationView> Deactivate(ConfigurationVersion request, CancellationToken ct) => administration.SetConfigurationActive(request, Actor, false, ct);
    [HttpPost("test"), EnableRateLimiting(EmailConfigurationTestRateLimit.Policy)]
    public Task<ValidationView> Test(CancellationToken ct) => administration.ValidateConfiguration(ct);
}
