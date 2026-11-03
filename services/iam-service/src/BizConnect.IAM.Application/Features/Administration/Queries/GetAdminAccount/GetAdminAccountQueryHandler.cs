using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;

public sealed class GetAdminAccountQueryHandler(IAccountAdministrationStore store, AdminAccountActions admin, TimeProvider clock)
    : IRequestHandler<GetAdminAccountQuery, AdminAccountDetail>
{
    public async Task<AdminAccountDetail> Handle(GetAdminAccountQuery request, CancellationToken ct)
    {
        await admin.RequireAsync("iam.accounts.read", ct);
        return await store.DetailAsync(request.AccountId, clock.GetUtcNow(), ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
    }
}
