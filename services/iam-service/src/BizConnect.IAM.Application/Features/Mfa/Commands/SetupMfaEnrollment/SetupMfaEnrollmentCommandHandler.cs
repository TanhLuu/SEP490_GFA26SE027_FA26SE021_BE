using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.SetupMfaEnrollment;

public sealed class SetupMfaEnrollmentCommandHandler(MfaService mfa) : IRequestHandler<SetupMfaEnrollmentCommand, MfaSetupResult>
{
    public Task<MfaSetupResult> Handle(SetupMfaEnrollmentCommand request, CancellationToken cancellationToken)
        => mfa.EnrollmentSetupAsync(request.Request.ChallengeToken, cancellationToken);
}
