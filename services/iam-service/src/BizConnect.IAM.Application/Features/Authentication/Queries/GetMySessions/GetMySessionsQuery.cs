using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;

public sealed record GetMySessionsQuery(Guid AccountId, Guid CurrentSessionId, int PageNumber, int PageSize) : IQuery<IReadOnlyList<SessionView>>;
