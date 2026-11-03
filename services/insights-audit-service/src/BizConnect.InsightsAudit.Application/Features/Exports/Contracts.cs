using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Application.Features.Exports;

public sealed record ExportInput(string ReportCode, string Format, PeriodFilter Period);
public sealed record ExportStatus(Guid Id, string Kind, ExportJobStatus Status, string? Format,
    DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ExpiresAt, string? Checksum);
public sealed record ExportDownload(byte[] Bytes, string ContentType, string FileName, string Checksum);

/// <summary>Report and audit export jobs. Files are rendered later by the export worker.</summary>
public interface IExportStore
{
    Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null);
    Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task<int> ProcessExportsAsync(CancellationToken ct);
}
