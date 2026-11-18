using BizConnect.InsightsAudit.Application.Features.Exports;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed class ExportRendering : IExportRenderer
{
    public byte[] Render(IReadOnlyList<string[]> rows, string sheetName) => ExportRenderer.Render(rows, sheetName);
}
public sealed class ExportDiagnostics(ILogger<ExportDiagnostics> logger) : IExportDiagnostics
{
    public void Failed(Guid job, string code) => logger.LogWarning("Insights export failed: {JobId}, {FailureCode}", job, code);
}
