using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Commands.ConfirmMfaEnrollment;

public sealed class ConfirmMfaEnrollmentCommandHandler(MfaService mfa) : IRequestHandler<ConfirmMfaEnrollmentCommand, MfaEnrollmentResult>
{
    public Task<MfaEnrollmentResult> Handle(ConfirmMfaEnrollmentCommand request, CancellationToken cancellationToken)
        => mfa.EnrollmentConfirmAsync(request.Request.ChallengeToken, request.Request.FactorId, request.Request.Code, cancellationToken);
}
