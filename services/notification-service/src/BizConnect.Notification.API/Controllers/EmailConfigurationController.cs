using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;
using BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;
using BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;
using BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailProviders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.Notification.API.Controllers;

[ApiController, Route("api/admin/email-configuration"), Authorize(Policy = NotificationAuthentication.AdminPolicy)]
public sealed class EmailConfigurationController(IMediator mediator) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]
    public Task<ConfigurationState> Get(CancellationToken ct) => mediator.Send(new GetEmailConfigurationQuery(), ct);
    [HttpGet("providers")]
    public Task<ProviderView[]> Providers(CancellationToken ct) => mediator.Send(new GetEmailProvidersQuery(), ct);
    [HttpPut]
    public Task<EmailConfigurationView> Save(SaveEmailConfiguration request, CancellationToken ct) => mediator.Send(new SaveConfigurationCommand(request, Actor), ct);
    [HttpPost("activate")]
    public Task<EmailConfigurationView> Activate(ConfigurationVersion request, CancellationToken ct) => mediator.Send(new SetConfigurationActiveCommand(request, Actor, true), ct);
    [HttpPost("deactivate")]
    public Task<EmailConfigurationView> Deactivate(ConfigurationVersion request, CancellationToken ct) => mediator.Send(new SetConfigurationActiveCommand(request, Actor, false), ct);
    [HttpPost("test"), EnableRateLimiting(EmailConfigurationTestRateLimit.Policy)]
    public Task<ValidationView> Test(CancellationToken ct) => mediator.Send(new TestConfigurationCommand(), ct);
}
