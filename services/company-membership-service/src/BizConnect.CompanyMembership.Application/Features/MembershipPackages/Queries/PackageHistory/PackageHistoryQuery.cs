using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
public sealed record PackageHistoryQuery(Guid company, Guid memberId) : IRequest<IReadOnlyList<PackageSubscriptionView>>;
