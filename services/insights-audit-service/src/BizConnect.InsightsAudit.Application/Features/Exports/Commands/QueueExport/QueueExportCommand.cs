using BizConnect.InsightsAudit.Application.Abstractions.Messaging;
using BizConnect.InsightsAudit.Application.Features.Audit;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;

/// <summary>Exactly one of Report or Audit is set.</summary>
public sealed record QueueExportCommand(Guid? TenantId, ExportInput? Report, AuditFilter? Audit, Guid? Correlation) : ICommand<ExportStatus>;
