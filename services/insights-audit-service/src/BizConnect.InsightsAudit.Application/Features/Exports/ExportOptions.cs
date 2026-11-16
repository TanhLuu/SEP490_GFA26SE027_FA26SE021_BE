namespace BizConnect.InsightsAudit.Application.Features.Exports;

public sealed record ExportOptions(int MaxOutstandingPerAccount = 10, int MaxAuditRows = 200000,
    int LifetimeMinutes = 10080, string PdfFontFamily = "DejaVu Sans");
