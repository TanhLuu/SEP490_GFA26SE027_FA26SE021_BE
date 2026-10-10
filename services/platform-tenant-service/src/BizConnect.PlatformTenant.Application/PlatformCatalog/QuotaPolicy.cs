using MediatR;
namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record QuotaPolicy(Guid TenantId, string Code, bool Operational, decimal? LimitValue, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
public interface IQuotaPolicyReader { Task<QuotaPolicy> ReadAsync(Guid tenantId, string code, CancellationToken ct); }
public sealed record GetQuotaPolicyQuery(Guid TenantId, string Code) : IRequest<QuotaPolicy>;
public sealed class GetQuotaPolicyHandler(IQuotaPolicyReader reader) : IRequestHandler<GetQuotaPolicyQuery, QuotaPolicy>
{
    public Task<QuotaPolicy> Handle(GetQuotaPolicyQuery query, CancellationToken ct) => reader.ReadAsync(query.TenantId, query.Code, ct);
}
