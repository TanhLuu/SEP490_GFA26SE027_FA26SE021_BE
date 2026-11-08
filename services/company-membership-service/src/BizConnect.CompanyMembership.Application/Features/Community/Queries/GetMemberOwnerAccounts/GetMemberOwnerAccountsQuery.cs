using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
public sealed record GetMemberOwnerAccountsQuery(Guid TenantId, int Page, IReadOnlyList<Guid>? PackageIds = null, int? ExpiringWithinDays = null) : IQuery<MemberOwnerAccounts>;
