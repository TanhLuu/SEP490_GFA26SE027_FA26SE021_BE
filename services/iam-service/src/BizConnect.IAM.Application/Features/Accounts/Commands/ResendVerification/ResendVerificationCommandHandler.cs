using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;

public sealed class ResendVerificationCommandHandler(AccountActions actions) : IRequestHandler<ResendVerificationCommand, Unit>
{
    public async Task<Unit> Handle(ResendVerificationCommand request, CancellationToken ct)
    {
        await actions.RequestAsync(request.Request.Email, AccountActionTokenPurpose.EMAIL_VERIFICATION, ct);
        return Unit.Value;
    }
}
