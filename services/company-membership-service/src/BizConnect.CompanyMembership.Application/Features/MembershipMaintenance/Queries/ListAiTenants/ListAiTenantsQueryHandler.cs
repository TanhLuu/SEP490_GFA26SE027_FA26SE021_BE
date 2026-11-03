using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;
public sealed class ListAiTenantsQueryHandler(IMembershipMaintenanceStore store) : IRequestHandler<ListAiTenantsQuery, Guid[]>
{
    public Task<Guid[]> Handle(ListAiTenantsQuery request, CancellationToken ct) => store.AiTenantsAsync(request.After, ct);
}
