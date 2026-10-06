using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.ListAdminAccounts;

public sealed class ListAdminAccountsQueryHandler(AccountAdministrationService accounts) : IRequestHandler<ListAdminAccountsQuery, Page<AdminAccountView>>
{
    public Task<Page<AdminAccountView>> Handle(ListAdminAccountsQuery request, CancellationToken cancellationToken)
        => accounts.ListAsync(request.Search, request.Status, request.CreationSource, request.EmailVerified, request.PageNumber, request.PageSize, cancellationToken);
}
