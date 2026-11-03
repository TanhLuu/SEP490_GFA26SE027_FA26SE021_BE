using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;

public sealed class GetMySessionsQueryHandler(IAuthenticationStore store) : IRequestHandler<GetMySessionsQuery, IReadOnlyList<SessionView>>
{
    public Task<IReadOnlyList<SessionView>> Handle(GetMySessionsQuery request, CancellationToken cancellationToken)
    {
        ScopeRules.Pagination(request.PageNumber, request.PageSize);
        return store.SessionsAsync(request.AccountId, request.CurrentSessionId, cancellationToken, request.PageNumber, request.PageSize);
    }
}
