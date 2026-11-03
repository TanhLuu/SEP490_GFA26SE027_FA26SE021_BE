using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;

public sealed class SearchAuditQueryHandler(ICurrentActor actor, IAuditStore store, IAuditRefresh? auditRefresh = null)
    : IRequestHandler<SearchAuditQuery, PageResult<AuditEvent>>
{
    public async Task<PageResult<AuditEvent>> Handle(SearchAuditQuery request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_AUDIT_READ"); AuditRules.Validate(request.Filter);
        // Authorization precedes reconciliation: unauthorized requests never invoke an owner service.
        var sync = auditRefresh is not null
            ? await auditRefresh.RefreshAsync(request.TenantId, ct) : null;
        var result = await store.SearchAsync(request.TenantId, request.Filter, ct);
        if (actor.Role == "SUPER_ADMIN" && request.TenantId is not null)
            await store.PrivilegedAsync(id, request.TenantId, "AUDIT_SEARCH", null, request.Correlation, ct);
        return result with { Synchronization = sync };
    }
}
