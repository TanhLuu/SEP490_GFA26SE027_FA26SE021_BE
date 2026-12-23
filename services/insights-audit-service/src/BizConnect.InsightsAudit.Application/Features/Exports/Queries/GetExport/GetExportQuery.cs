using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;

public sealed record GetExportQuery(Guid? TenantId, Guid Id) : IQuery<ExportStatus>;
