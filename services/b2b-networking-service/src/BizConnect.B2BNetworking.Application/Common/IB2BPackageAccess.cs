using MediatR;

namespace BizConnect.B2BNetworking.Application.Common;

public interface IB2BPackageAccess
{
    Task RequireAsync(object request, CancellationToken ct);
    Task RequireCompanyAsync(Guid company, CancellationToken ct);
    Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct);
    /// <summary>Actor-free check used by background jobs (e.g. recommendation refresh).</summary>
    Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct);
}
