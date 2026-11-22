using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListPendingPayments;
public sealed class ListPendingPaymentsQueryHandler(IMembershipMaintenanceStore store) : IRequestHandler<ListPendingPaymentsQuery, Guid[]>
{
    public Task<Guid[]> Handle(ListPendingPaymentsQuery request, CancellationToken ct) => store.PendingPaymentsAsync(request.Offset, ct);
}
