using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;
public sealed record ListAiTenantsQuery(Guid? After) : IRequest<Guid[]>;
