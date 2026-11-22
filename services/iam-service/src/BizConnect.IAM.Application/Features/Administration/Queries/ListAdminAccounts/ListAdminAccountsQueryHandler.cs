using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;

public sealed class ListAdminAccountsQueryHandler(IAccountAdministrationStore store, AdminAccountActions admin, TimeProvider clock)
    : IRequestHandler<ListAdminAccountsQuery, Page<AdminAccountView>>
{
    public async Task<Page<AdminAccountView>> Handle(ListAdminAccountsQuery request, CancellationToken ct)
    {
        var (search, status, source, page, size) = (request.Search, request.Status, request.CreationSource, request.PageNumber, request.PageSize);
        await admin.RequireAsync("iam.accounts.read", ct); ScopeRules.Pagination(page, size);
        if (search?.Length > 320 || (status.HasValue && !Enum.IsDefined(status.Value)) || (source.HasValue && !Enum.IsDefined(source.Value))) throw new IamException("INVALID_ACCOUNT_FILTER");
        return await store.ListAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant(), status, source, request.EmailVerified, page, size, clock.GetUtcNow(), ct);
    }
}
