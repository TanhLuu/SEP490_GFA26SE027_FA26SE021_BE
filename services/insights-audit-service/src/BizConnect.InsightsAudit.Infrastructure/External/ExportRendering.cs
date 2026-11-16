using BizConnect.InsightsAudit.Application.Features.Exports;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.External;

public sealed class ExportRendering : IExportRenderer
{
    public byte[] Render(string format, IReadOnlyList<string[]> rows, string fontFamily, string sheetName) =>
        ExportRenderer.Render(format, rows, fontFamily, sheetName);
}
public sealed class ExportDiagnostics(ILogger<ExportDiagnostics> logger) : IExportDiagnostics
{
    public void Failed(Guid job, string code) => logger.LogWarning("Insights export failed: {JobId}, {FailureCode}", job, code);
}
