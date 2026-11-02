using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
/// <summary>Business Owner accounts of one page of ACTIVE member companies (notification fan-out for Community).</summary>
public sealed record MemberOwnerAccounts(Guid TenantId, IReadOnlyList<Guid> AccountIds, int Page, bool HasMore, IReadOnlyList<Guid>? CompanyIds = null);
