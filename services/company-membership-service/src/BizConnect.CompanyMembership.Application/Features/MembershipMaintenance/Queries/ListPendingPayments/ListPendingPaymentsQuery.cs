using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListPendingPayments;
public sealed record ListPendingPaymentsQuery(int Offset) : IRequest<Guid[]>;
