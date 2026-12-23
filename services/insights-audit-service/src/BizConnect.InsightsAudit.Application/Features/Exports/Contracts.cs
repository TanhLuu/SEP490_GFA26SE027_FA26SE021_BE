using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;

namespace BizConnect.InsightsAudit.Application.Features.Exports;

/// <param name="FileName">Readable download name, e.g. nhat-ky-hoat-dong_14-11-2026_1832.xlsx.</param>
public sealed record ExportStatus(Guid Id, string Kind, ExportJobStatus Status, string? Format,
    DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ExpiresAt, string FileName = "");
public sealed record ExportDownload(byte[] Bytes, string ContentType, string FileName, string Checksum);

/// <summary>Audit export jobs. Files are rendered later by the export worker.</summary>
public interface IExportStore
{
    Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, AuditFilter audit, CancellationToken ct, Guid? correlation = null, int capacity = 10);
    Task<ExportStatus?> StatusAsync(Guid id, Guid? tenant, Guid actor, CancellationToken ct);
    /// <summary>The caller's own exports in this scope, newest first.</summary>
    Task<IReadOnlyList<ExportStatus>> ListAsync(Guid? tenant, Guid actor, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ExportStatus>>([]);
    Task<ExportDownload> DownloadAsync(Guid id, Guid? tenant, Guid actor, CancellationToken ct);
}

public interface IExportFiles
{
    Task WriteAsync(string key, byte[] bytes, CancellationToken ct);
    Task<byte[]> ReadAsync(string key, CancellationToken ct);
    void Delete(string key);
}
/// <summary>Renders the rows as an Excel workbook (.xlsx), the only export format.</summary>
public interface IExportRenderer
{
    byte[] Render(IReadOnlyList<string[]> rows, string sheetName);
}
public interface IExportDiagnostics
{
    void Failed(Guid job, string code);
}

/// <summary>A connection-scoped processing session; each acquired job remains locked until its lease is disposed.</summary>
public interface IExportJobStore
{
    Task<IExportJobSession> OpenAsync(CancellationToken ct);
}
public interface IExportJobSession : IAsyncDisposable
{
    Task<IReadOnlyList<AuditExportJob>> ExpiredAsync(DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<Guid>> PendingAsync(CancellationToken ct);
    Task<IAsyncDisposable?> TryLockAsync(Guid id, CancellationToken ct);
    Task<AuditExportJob> LoadAsync(Guid id, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}
