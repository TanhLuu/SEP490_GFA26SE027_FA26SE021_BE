using MediatR;

using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.Community;
/// <summary>Business Owner accounts of one page of ACTIVE member companies (notification fan-out for Community).</summary>
/// <param name="Owners">Each owner account with its company, so a caller can tell which companies a notice reached.</param>
public sealed record MemberOwnerAccounts(Guid TenantId, IReadOnlyList<Guid> AccountIds, int Page, bool HasMore, IReadOnlyList<Guid>? CompanyIds = null,
    IReadOnlyList<MemberOwner>? Owners = null);
public sealed record MemberOwner(Guid CompanyId, Guid AccountId);
