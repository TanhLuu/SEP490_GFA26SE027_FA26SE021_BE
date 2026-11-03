using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;

public sealed class ForgotPasswordCommandHandler(AccountActions actions) : IRequestHandler<ForgotPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ForgotPasswordCommand request, CancellationToken ct)
    {
        await actions.RequestAsync(request.Request.Email, AccountActionTokenPurpose.PASSWORD_RESET, ct);
        return Unit.Value;
    }
}
