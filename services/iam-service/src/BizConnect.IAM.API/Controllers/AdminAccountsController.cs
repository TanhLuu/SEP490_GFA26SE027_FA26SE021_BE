using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Administration.Commands.ForceRevokeSessions;
using BizConnect.IAM.Application.Features.Administration.Commands.ResetAccountMfa;
using BizConnect.IAM.Application.Features.Administration.Queries.GetAccountStatusHistory;
using BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;
using BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/admin/accounts"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<Page<AdminAccountView>> List(CancellationToken ct, string? search = null, AccountStatus? status = null, AccountCreationSource? creationSource = null,
        bool? emailVerified = null, int page = 1, int pageSize = 20) => mediator.Send(new ListAdminAccountsQuery(search, status, creationSource, emailVerified, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<AdminAccountDetail> Get(Guid id, CancellationToken ct) => mediator.Send(new GetAdminAccountQuery(id), ct);
    [HttpGet("{id:guid}/status-history")]
    public Task<IReadOnlyList<AccountStatusHistoryEntry>> StatusHistory(Guid id, CancellationToken ct) =>
        mediator.Send(new GetAccountStatusHistoryQuery(id), ct);
    [HttpPost("{id:guid}/suspend")]
    public Task<AdminAccountView> Suspend(Guid id, AdminActionRequest request, CancellationToken ct) => mediator.Send(new ChangeAccountStateCommand(id, "suspend", request), ct);
    [HttpPost("{id:guid}/reactivate")]
    public Task<AdminAccountView> Reactivate(Guid id, AdminActionRequest request, CancellationToken ct) => mediator.Send(new ChangeAccountStateCommand(id, "reactivate", request), ct);
    /// <summary>Gives the account to a new person (new email, temporary password); what it administers stays bound to it.</summary>
    [HttpPost("{id:guid}/handover")]
    public Task<AccountHandoverResult> HandOver(Guid id, AccountHandoverRequest request, CancellationToken ct) =>
        mediator.Send(new BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount.HandOverAccountCommand(id, request), ct);
    /// <summary>For a holder who lost both the authenticator app and the recovery codes: removes MFA, ends every session and emails a temporary password to the current address.</summary>
    [HttpPost("{id:guid}/mfa/reset")]
    public Task<MfaResetResult> ResetMfa(Guid id, AdminActionRequest request, CancellationToken ct) => mediator.Send(new ResetAccountMfaCommand(id, request), ct);
    [HttpPost("{id:guid}/sessions/revoke")]
    public Task<ForceRevokeResult> Revoke(Guid id, AdminActionRequest request, CancellationToken ct) => mediator.Send(new ForceRevokeSessionsCommand(id, request), ct);
}
