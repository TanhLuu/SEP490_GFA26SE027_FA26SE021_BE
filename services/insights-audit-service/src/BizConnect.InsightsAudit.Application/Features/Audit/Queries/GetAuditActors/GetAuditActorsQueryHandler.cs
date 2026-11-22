using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Audit.Queries.GetAuditActors;

public sealed class GetAuditActorsQueryHandler(ICurrentActor actor, IAuditActorNames names)
    : IRequestHandler<GetAuditActorsQuery, IReadOnlyList<AuditActorLabel>>
{
    public const int MaximumAccounts = 50;

    public async Task<IReadOnlyList<AuditActorLabel>> Handle(GetAuditActorsQuery request, CancellationToken ct)
    {
        // Same permission as reading the log itself.
        InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_AUDIT_READ");
        var accounts = request.Accounts.Where(x => x != Guid.Empty).Distinct().ToArray();
        ReportingRules.Require(accounts.Length <= MaximumAccounts, "TOO_MANY_ACTORS", InsightsFailureKind.Invalid);
        return accounts.Length == 0 ? [] : await names.ReadAsync(request.TenantId, accounts, ct);
    }
}
