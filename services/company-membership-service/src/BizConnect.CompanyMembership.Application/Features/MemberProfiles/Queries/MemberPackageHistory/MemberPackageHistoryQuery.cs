using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
public sealed record MemberPackageHistoryQuery(Guid tenant, Guid id) : IRequest<IReadOnlyList<MemberPackageTerm>>;
