using MediatR;

using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.Community;
/// <summary>Business Owner accounts of one page of ACTIVE member companies (notification fan-out for Community).</summary>
/// <param name="Owners">Each owner account with its company, so a caller can tell which companies a notice reached.</param>
/// <param name="NextAfter">Cursor for the next page (the last company of this one) when <paramref name="HasMore"/>.</param>
public sealed record MemberOwnerAccounts(Guid TenantId, IReadOnlyList<Guid> AccountIds, int Page, bool HasMore, IReadOnlyList<Guid>? CompanyIds = null,
    IReadOnlyList<MemberOwner>? Owners = null, Guid? NextAfter = null);
public sealed record MemberOwner(Guid CompanyId, Guid AccountId);
