using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExports;

/// <summary>The files the caller exported in this scope (association, or platform when TenantId is null).</summary>
public sealed record GetExportsQuery(Guid? TenantId) : IQuery<IReadOnlyList<ExportStatus>>;
