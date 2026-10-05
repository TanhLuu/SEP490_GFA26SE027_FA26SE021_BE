using BizConnect.IAM.Application.Features.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("iam-public")]
[RequestSizeLimit(16_384)]
public sealed class AuthController(AccountLifecycleService accounts) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<RegisteredAccount>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await accounts.RegisterAsync(request, ct));

    [HttpPost("verify-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Verify(VerifyEmailRequest request, CancellationToken ct)
    {
        await accounts.VerifyEmailAsync(request.Token, ct);
        return NoContent();
    }

    [HttpPost("resend-verification")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Resend(EmailRequest request, CancellationToken ct)
    {
        await accounts.ResendVerificationAsync(request.Email, ct);
        return Accepted(new { message = "If the account is eligible, verification instructions will be sent." });
    }

    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Forgot(EmailRequest request, CancellationToken ct)
    {
        await accounts.ForgotPasswordAsync(request.Email, ct);
        return Accepted(new { message = "If the account is eligible, password reset instructions will be sent." });
    }

    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reset(ResetPasswordRequest request, CancellationToken ct)
    {
        await accounts.ResetPasswordAsync(request, ct);
        return NoContent();
    }
}

