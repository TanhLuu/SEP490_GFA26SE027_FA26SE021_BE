using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;

public sealed record DownloadExportQuery(Guid? TenantId, Guid Id, bool Audit) : IQuery<ExportDownload>;
