using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.DisableTotp;
using BizConnect.IAM.Application.Features.Mfa.Commands.IssueStepUp;
using BizConnect.IAM.Application.Features.Mfa.Commands.RegenerateRecoveryCodes;
using BizConnect.IAM.Application.Features.Mfa.Commands.ReverifyMfa;
using BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;
using BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/accounts/me/mfa"), EnableRateLimiting("iam-mfa"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyMfaController(IMediator mediator, ICurrentAccount current) : ControllerBase
{
    [HttpGet]
    public Task<MfaStatus> Status(CancellationToken ct) => mediator.Send(new GetMfaStatusQuery(current.AccountId, current.SessionId), ct);
    [HttpPost("totp/setup")]
    public Task<MfaSetupResult> Setup(MfaPasswordRequest request, CancellationToken ct)
        => mediator.Send(new SetupTotpCommand(current.AccountId, current.SessionId, request, false), ct);
    [HttpPost("totp/confirm")]
    public Task<MfaRecoveryResult> Confirm(MfaConfirmRequest request, CancellationToken ct)
        => mediator.Send(new ConfirmTotpCommand(current.AccountId, current.SessionId, request, false), ct);
    [HttpPost("totp/reset")]
    public Task<MfaSetupResult> Reset(MfaPasswordRequest request, CancellationToken ct)
        => mediator.Send(new SetupTotpCommand(current.AccountId, current.SessionId, request, true), ct);
    [HttpPost("totp/reset/confirm")]
    public Task<MfaRecoveryResult> ConfirmReset(MfaConfirmRequest request, CancellationToken ct)
        => mediator.Send(new ConfirmTotpCommand(current.AccountId, current.SessionId, request, true), ct);
    [HttpPost("recovery-codes/regenerate")]
    public Task<MfaRecoveryResult> Regenerate(MfaPasswordRequest request, CancellationToken ct)
        => mediator.Send(new RegenerateRecoveryCodesCommand(current.AccountId, current.SessionId, request), ct);
    /// <summary>Proof for another service that the caller just re-entered the password (and MFA code); valid 5 minutes, one purpose.</summary>
    [HttpPost("~/api/accounts/me/step-up")]
    public Task<StepUpResult> StepUp(StepUpRequest request, CancellationToken ct)
        => mediator.Send(new IssueStepUpCommand(current.AccountId, current.SessionId, request), ct);
    [HttpPost("reverify")]
    public async Task<IActionResult> Reverify(MfaCodeRequest request, CancellationToken ct)
    { await mediator.Send(new ReverifyMfaCommand(current.AccountId, current.SessionId, request), ct); return NoContent(); }
    [HttpDelete("totp")]
    public async Task<IActionResult> Disable([FromBody] MfaPasswordRequest request, CancellationToken ct)
    { await mediator.Send(new DisableTotpCommand(current.AccountId, current.SessionId, request), ct); return NoContent(); }
}
