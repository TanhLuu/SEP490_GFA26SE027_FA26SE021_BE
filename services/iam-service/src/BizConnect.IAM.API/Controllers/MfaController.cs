using BizConnect.IAM.Application.Features.Mfa;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, AllowAnonymous, Route("api/auth/mfa"), EnableRateLimiting("iam-mfa"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MfaController(MfaService mfa) : ControllerBase
{
    [HttpPost("verify")]
    [ProducesResponseType<BizConnect.IAM.Application.Features.Authentication.TokenPair>(200)]
    public async Task<IActionResult> Verify(MfaChallengeRequest request, CancellationToken ct)
        => Ok(await mfa.VerifyLoginAsync(request.ChallengeToken, request.Code, ct: ct));
    [HttpPost("recovery")]
    [ProducesResponseType<BizConnect.IAM.Application.Features.Authentication.TokenPair>(200)]
    public async Task<IActionResult> Recovery(MfaRecoveryRequest request, CancellationToken ct)
        => Ok(await mfa.VerifyLoginAsync(request.ChallengeToken, request.RecoveryCode, true, ct));
    [HttpPost("enroll/totp/setup")]
    public Task<MfaSetupResult> Setup(MfaEnrollRequest request, CancellationToken ct) => mfa.EnrollmentSetupAsync(request.ChallengeToken, ct);
    [HttpPost("enroll/totp/confirm")]
    public Task<MfaEnrollmentResult> Confirm(MfaEnrollConfirmRequest request, CancellationToken ct)
        => mfa.EnrollmentConfirmAsync(request.ChallengeToken, request.FactorId, request.Code, ct);
}
