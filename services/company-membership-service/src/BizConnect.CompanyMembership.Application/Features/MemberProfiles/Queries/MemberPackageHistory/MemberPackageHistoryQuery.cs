using MediatR;

using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
public sealed record MemberPackageHistoryQuery(Guid tenant, Guid id) : IRequest<IReadOnlyList<MemberPackageTerm>>;
