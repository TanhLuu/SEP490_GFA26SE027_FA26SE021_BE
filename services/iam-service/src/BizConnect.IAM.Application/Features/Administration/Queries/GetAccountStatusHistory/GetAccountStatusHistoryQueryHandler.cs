using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.GetAccountStatusHistory;

public sealed class GetAccountStatusHistoryQueryHandler(IAccountAdministrationStore store, AdminAccountActions admin)
    : IRequestHandler<GetAccountStatusHistoryQuery, IReadOnlyList<AccountStatusHistoryEntry>>
{
    /// <summary>Enough for any account's administrative history; older entries are not expected in practice.</summary>
    private const int Limit = 200;

    public async Task<IReadOnlyList<AccountStatusHistoryEntry>> Handle(GetAccountStatusHistoryQuery request, CancellationToken ct)
    {
        await admin.RequireAsync("iam.accounts.read", ct);
        return await store.StatusHistoryAsync(request.AccountId, Limit, ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
    }
}
