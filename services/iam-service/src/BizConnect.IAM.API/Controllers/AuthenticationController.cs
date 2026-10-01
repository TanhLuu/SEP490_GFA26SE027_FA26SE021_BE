using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Route("api/auth"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthenticationController(AuthenticationService authentication, ICurrentAccount current) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("iam-login")]
    [ProducesResponseType<TokenPair>(200)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
        => Ok(await authentication.LoginAsync(request, HttpContext.Connection.RemoteIpAddress, ct));
    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting("iam-refresh")]
    public Task<TokenPair> Refresh(RefreshRequest request, CancellationToken ct)
        => authentication.RefreshAsync(request.RefreshToken, ct);
    [HttpPost("logout"), Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await authentication.LogoutAsync(current.AccountId, current.SessionId, ct);
        return NoContent();
    }
    [HttpPost("logout-all"), Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken ct)
    {
        await authentication.LogoutAllAsync(current.AccountId, ct);
        return NoContent();
    }
}
