using MediatR;

namespace BizConnect.IAM.Application.Features.Mfa.Queries.GetMfaStatus;

public sealed class GetMfaStatusQueryHandler(MfaService mfa) : IRequestHandler<GetMfaStatusQuery, MfaStatus>
{
    public Task<MfaStatus> Handle(GetMfaStatusQuery request, CancellationToken cancellationToken)
        => mfa.StatusAsync(request.AccountId, request.SessionId, cancellationToken);
}
