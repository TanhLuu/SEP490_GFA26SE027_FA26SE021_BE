using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases;
public sealed record ListOverduePurchasesQuery(DateTimeOffset Now, Guid[] Skip) : IRequest<Guid[]>;
