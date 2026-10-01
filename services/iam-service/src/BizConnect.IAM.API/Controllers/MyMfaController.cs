using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/accounts/me/mfa"), EnableRateLimiting("iam-mfa"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyMfaController(MfaService mfa, ICurrentAccount current) : ControllerBase
{
    [HttpGet]
    public Task<MfaStatus> Status(CancellationToken ct) => mfa.StatusAsync(current.AccountId, current.SessionId, ct);
    [HttpPost("totp/setup")]
    public Task<MfaSetupResult> Setup(MfaPasswordRequest request, CancellationToken ct)
        => mfa.SetupAsync(current.AccountId, current.SessionId, request.CurrentPassword, ct: ct);
    [HttpPost("totp/confirm")]
    public Task<MfaRecoveryResult> Confirm(MfaConfirmRequest request, CancellationToken ct)
        => mfa.ConfirmAsync(current.AccountId, current.SessionId, request.FactorId, request.Code, ct: ct);
    [HttpPost("totp/reset")]
    public Task<MfaSetupResult> Reset(MfaPasswordRequest request, CancellationToken ct)
        => mfa.SetupAsync(current.AccountId, current.SessionId, request.CurrentPassword, true, ct);
    [HttpPost("totp/reset/confirm")]
    public Task<MfaRecoveryResult> ConfirmReset(MfaConfirmRequest request, CancellationToken ct)
        => mfa.ConfirmAsync(current.AccountId, current.SessionId, request.FactorId, request.Code, true, ct);
    [HttpPost("recovery-codes/regenerate")]
    public Task<MfaRecoveryResult> Regenerate(MfaPasswordRequest request, CancellationToken ct)
        => mfa.RegenerateAsync(current.AccountId, current.SessionId, request.CurrentPassword, ct);
    [HttpPost("reverify")]
    public async Task<IActionResult> Reverify(MfaCodeRequest request, CancellationToken ct)
    { await mfa.ReverifyAsync(current.AccountId, current.SessionId, request.Code, ct); return NoContent(); }
    [HttpDelete("totp")]
    public async Task<IActionResult> Disable([FromBody] MfaPasswordRequest request, CancellationToken ct)
    { await mfa.DisableAsync(current.AccountId, current.SessionId, request.CurrentPassword, ct); return NoContent(); }
}
