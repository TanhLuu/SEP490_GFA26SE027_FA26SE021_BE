using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
public sealed record PackageHistoryQuery(Guid company, Guid memberId) : IRequest<IReadOnlyList<PackageSubscriptionView>>;
