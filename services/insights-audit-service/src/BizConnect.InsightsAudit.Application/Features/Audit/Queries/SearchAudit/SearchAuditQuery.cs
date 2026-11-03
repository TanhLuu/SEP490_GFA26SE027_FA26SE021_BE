using BizConnect.InsightsAudit.Application.Abstractions.Messaging;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;

/// <summary>TenantId null is the platform-wide Super Admin search.</summary>
public sealed record SearchAuditQuery(Guid? TenantId, AuditFilter Filter, Guid? Correlation) : IQuery<PageResult<AuditEvent>>;
