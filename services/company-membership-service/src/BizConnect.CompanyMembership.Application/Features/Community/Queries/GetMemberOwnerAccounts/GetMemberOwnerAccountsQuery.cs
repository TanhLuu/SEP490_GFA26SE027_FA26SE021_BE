using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
public sealed record GetMemberOwnerAccountsQuery(Guid TenantId, int Page, IReadOnlyList<Guid>? PackageIds = null) : IQuery<MemberOwnerAccounts>;
