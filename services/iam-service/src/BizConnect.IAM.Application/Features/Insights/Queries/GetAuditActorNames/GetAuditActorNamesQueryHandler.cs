using MediatR;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetAuditActorNames;

public sealed class GetAuditActorNamesQueryHandler(IAuditActorNameReader reader) : IRequestHandler<GetAuditActorNamesQuery, IReadOnlyList<AuditActorName>>
{
    public const int MaximumAccounts = 50;

    public Task<IReadOnlyList<AuditActorName>> Handle(GetAuditActorNamesQuery r, CancellationToken ct) =>
        reader.ReadAsync(r.Accounts.Where(x => x != Guid.Empty).Distinct().Take(MaximumAccounts).ToArray(), r.Tenant is null, ct);
}
