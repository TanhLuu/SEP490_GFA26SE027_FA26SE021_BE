using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;

public sealed class GetMyProfileQueryHandler(AccountLifecycleService accounts) : IRequestHandler<GetMyProfileQuery, AccountProfile>
{
    public Task<AccountProfile> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
        => accounts.GetMyProfileAsync(request.AccountId, cancellationToken);
}
