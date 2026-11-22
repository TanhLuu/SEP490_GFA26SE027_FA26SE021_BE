using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;

public sealed class GetMyProfileQueryHandler(IAccountLifecycleStore store, AccountActions actions) : IRequestHandler<GetMyProfileQuery, AccountProfile>
{
    public async Task<AccountProfile> Handle(GetMyProfileQuery request, CancellationToken ct)
        => await actions.ProfileAsync(await store.FindAccountAsync(request.AccountId, ct)
            ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound), ct);
}
