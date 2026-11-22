using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases;
public sealed class ListOverduePurchasesQueryHandler(IMembershipMaintenanceStore store) : IRequestHandler<ListOverduePurchasesQuery, Guid[]>
{
    public Task<Guid[]> Handle(ListOverduePurchasesQuery request, CancellationToken ct) => store.OverduePurchasesAsync(request.Now, request.Skip, ct);
}
