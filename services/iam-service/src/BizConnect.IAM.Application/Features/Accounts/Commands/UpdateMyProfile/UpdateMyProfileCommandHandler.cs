using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;

public sealed class UpdateMyProfileCommandHandler(AccountLifecycleService accounts) : IRequestHandler<UpdateMyProfileCommand, AccountProfile>
{
    public Task<AccountProfile> Handle(UpdateMyProfileCommand request, CancellationToken cancellationToken)
        => accounts.UpdateMyProfileAsync(request.AccountId, request.Request, cancellationToken);
}
