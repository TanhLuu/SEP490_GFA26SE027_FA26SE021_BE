using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/admin/accounts"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAccountsController(AccountAdministrationService accounts) : ControllerBase
{
    [HttpGet]
    public Task<Page<AdminAccountView>> List(CancellationToken ct, string? search = null, AccountStatus? status = null, AccountCreationSource? creationSource = null,
        bool? emailVerified = null, int page = 1, int pageSize = 20) => accounts.ListAsync(search, status, creationSource, emailVerified, page, pageSize, ct);
    [HttpGet("{id:guid}")]
    public Task<AdminAccountDetail> Get(Guid id, CancellationToken ct) => accounts.GetAsync(id, ct);
    [HttpPost("{id:guid}/suspend")]
    public Task<AdminAccountView> Suspend(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ChangeStateAsync(id, "suspend", request, ct);
    [HttpPost("{id:guid}/reactivate")]
    public Task<AdminAccountView> Reactivate(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ChangeStateAsync(id, "reactivate", request, ct);
    [HttpPost("{id:guid}/lock")]
    public Task<AdminAccountView> Lock(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ChangeStateAsync(id, "lock", request, ct);
    [HttpPost("{id:guid}/unlock")]
    public Task<AdminAccountView> Unlock(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ChangeStateAsync(id, "unlock", request, ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<AdminAccountView> Deactivate(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ChangeStateAsync(id, "deactivate", request, ct);
    [HttpPost("{id:guid}/sessions/revoke")]
    public Task<ForceRevokeResult> Revoke(Guid id, AdminActionRequest request, CancellationToken ct) => accounts.ForceRevokeAsync(id, request, ct);
}
