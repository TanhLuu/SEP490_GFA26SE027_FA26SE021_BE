using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;

public sealed record GetReportQuery(Guid TenantId, string Code, PeriodFilter Period) : IQuery<ReportResult>;
