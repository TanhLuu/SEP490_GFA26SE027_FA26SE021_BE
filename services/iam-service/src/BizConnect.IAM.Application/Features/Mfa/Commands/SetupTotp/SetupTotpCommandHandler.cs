using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupTotp;

public sealed class SetupTotpCommandHandler(MfaService mfa) : IRequestHandler<SetupTotpCommand, MfaSetupResult>
{
    public Task<MfaSetupResult> Handle(SetupTotpCommand request, CancellationToken cancellationToken)
        => mfa.SetupAsync(request.AccountId, request.SessionId, request.Request.CurrentPassword, request.Reset, cancellationToken);
}
