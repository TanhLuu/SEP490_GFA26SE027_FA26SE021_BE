using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;

public sealed class QueueExportCommandHandler(ICurrentActor actor, IExportStore exports, ExportOptions? options = null)
    : IRequestHandler<QueueExportCommand, ExportStatus>
{
    public async Task<ExportStatus> Handle(QueueExportCommand request, CancellationToken ct)
    {
        var id = InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_EXPORT");
        InsightsAuthorization.Require(actor, request.TenantId, "INSIGHTS_AUDIT_READ"); AuditRules.Validate(request.Audit);
        return await exports.QueueAsync(request.TenantId, id, request.Audit, ct, request.Correlation, (options ?? new()).MaxOutstandingPerAccount);
    }
}
