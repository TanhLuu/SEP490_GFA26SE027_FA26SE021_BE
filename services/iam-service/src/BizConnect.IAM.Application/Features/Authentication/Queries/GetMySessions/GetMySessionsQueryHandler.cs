using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;

public sealed class GetMySessionsQueryHandler(AuthenticationService authentication) : IRequestHandler<GetMySessionsQuery, IReadOnlyList<SessionView>>
{
    public Task<IReadOnlyList<SessionView>> Handle(GetMySessionsQuery request, CancellationToken cancellationToken)
        => authentication.SessionsAsync(request.AccountId, request.CurrentSessionId, cancellationToken, request.PageNumber, request.PageSize);
}
