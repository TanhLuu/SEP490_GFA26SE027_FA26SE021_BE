using MediatR;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetTenantAdministrators;

public sealed class GetTenantAdministratorsQueryHandler(ITenantAdministratorReader reader) : IRequestHandler<GetTenantAdministratorsQuery, TenantAdministrators>
{
    public Task<TenantAdministrators> Handle(GetTenantAdministratorsQuery r, CancellationToken ct) => reader.ReadAsync(r.Tenant, ct);
}
