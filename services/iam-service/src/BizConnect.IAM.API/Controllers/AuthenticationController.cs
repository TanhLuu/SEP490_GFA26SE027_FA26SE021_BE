using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.Login;
using BizConnect.IAM.Application.Features.Authentication.Commands.Logout;
using BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;
using BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/auth"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthenticationController(IMediator mediator, ICurrentAccount current) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("iam-login")]
    [ProducesResponseType<TokenPair>(200)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new LoginCommand(request, HttpContext.Connection.RemoteIpAddress), ct));
    [HttpPost("initial-password"), AllowAnonymous, EnableRateLimiting("iam-login")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> InitialPassword(InitialPasswordRequest request, CancellationToken ct)
    {
        await mediator.Send(new BizConnect.IAM.Application.Features.Authentication.Commands.CompleteInitialPassword.CompleteInitialPasswordCommand(request), ct);
        return NoContent();
    }
    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting("iam-refresh")]
    public Task<TokenPair> Refresh(RefreshRequest request, CancellationToken ct)
        => mediator.Send(new RefreshSessionCommand(request), ct);
    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await mediator.Send(new LogoutCommand(current.AccountId, current.SessionId), ct);
        return NoContent();
    }
    [HttpPost("logout-all"), Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken ct)
    {
        await mediator.Send(new LogoutAllCommand(current.AccountId), ct);
        return NoContent();
    }
}
