using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.GetAdminAccount;

public sealed class GetAdminAccountQueryHandler(AccountAdministrationService accounts) : IRequestHandler<GetAdminAccountQuery, AdminAccountDetail>
{
    public Task<AdminAccountDetail> Handle(GetAdminAccountQuery request, CancellationToken cancellationToken)
        => accounts.GetAsync(request.AccountId, cancellationToken);
}
