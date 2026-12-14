using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
/// <param name="After">The last company of the previous page; without it, <paramref name="Page"/> is read by position.</param>
public sealed record GetMemberOwnerAccountsQuery(Guid TenantId, int Page, IReadOnlyList<Guid>? PackageIds = null, int? ExpiringWithinDays = null, Guid? After = null) : IQuery<MemberOwnerAccounts>;
