using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaLogin;
using BizConnect.IAM.Application.Features.Mfa.Commands.VerifyMfaRecovery;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, AllowAnonymous, Route("api/auth/mfa"), EnableRateLimiting("iam-mfa"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MfaController(IMediator mediator) : ControllerBase
{
    [HttpPost("verify")]
    [ProducesResponseType<BizConnect.IAM.Application.Features.Authentication.TokenPair>(200)]
    public async Task<IActionResult> Verify(MfaChallengeRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new VerifyMfaLoginCommand(request), ct));
    [HttpPost("recovery")]
    [ProducesResponseType<BizConnect.IAM.Application.Features.Authentication.TokenPair>(200)]
    public async Task<IActionResult> Recovery(MfaRecoveryRequest request, CancellationToken ct)
        => Ok(await mediator.Send(new VerifyMfaRecoveryCommand(request), ct));
    [HttpPost("enroll/totp/setup")]
    public Task<MfaSetupResult> Setup(MfaEnrollRequest request, CancellationToken ct) => mediator.Send(new SetupMfaEnrollmentCommand(request), ct);
    [HttpPost("enroll/totp/confirm")]
    public Task<MfaEnrollmentResult> Confirm(MfaEnrollConfirmRequest request, CancellationToken ct)
        => mediator.Send(new ConfirmMfaEnrollmentCommand(request), ct);
}
