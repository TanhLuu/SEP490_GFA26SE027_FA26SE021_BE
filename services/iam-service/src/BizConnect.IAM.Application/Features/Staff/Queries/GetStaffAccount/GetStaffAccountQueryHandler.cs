using BizConnect.IAM.Domain.Rules;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;

public sealed class GetStaffAccountQueryHandler(IAuthorizationStore transactions, IAccountLifecycleStore accounts, StaffActions staff)
    : IRequestHandler<GetStaffAccountQuery, StaffAccountDetail>
{
    public async Task<StaffAccountDetail> Handle(GetStaffAccountQuery request, CancellationToken ct)
    {
        var accountId = request.AccountId;
        var scope = await staff.RequireReadAsync(request.Scope, ct);
        // Only people who hold or held a role in this scope are its Staff; anyone else is "not found".
        var history = await transactions.AssignmentsAsync(scope, accountId, null, null, 1, 100, ct);
        var account = history.Items.Count == 0 ? null : await accounts.FindAccountAsync(accountId, ct);
        if (account is null) throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        var credential = await accounts.CredentialAsync(accountId, ct);
        var security = await accounts.SecurityAsync(accountId, ct);
        var creator = account.CreatedByAccountId is { } creatorId ? await accounts.FindAccountAsync(creatorId, ct) : null;
        var role = history.Items.LastOrDefault(a => a.Status == nameof(RoleAssignmentStatus.ACTIVE)) ?? history.Items[^1];
        return new(account.AccountId, account.DisplayName, account.Email, account.Phone, account.Status.Canonical().ToString(),
            account.CreatedAt, creator?.DisplayName, credential?.MustChangePassword == true, security?.LastSuccessfulLoginAt,
            history.Items, await transactions.RolePermissionsAsync(role.RoleId, ct));
    }
}
