using BizConnect.InsightsAudit.Application.Abstractions.Messaging;
using BizConnect.InsightsAudit.Application.Features.Audit;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;

/// <summary>Exports the audit log of one association, or of the platform when TenantId is null.</summary>
public sealed record QueueExportCommand(Guid? TenantId, AuditFilter Audit, Guid? Correlation) : ICommand<ExportStatus>;
