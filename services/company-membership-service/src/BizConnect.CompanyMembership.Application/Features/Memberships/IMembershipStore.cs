using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public interface IMembershipStore
{
    Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id, CancellationToken ct);
    Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct);
    Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct, string? search = null);
    Task<MembershipPage<Membership>> MembersAsync(Guid tenantId, MembershipStatus? status, DateTimeOffset? endsBefore, string? search, int page, int size, CancellationToken ct);
    Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct, string? search = null, string? billingCycle = null);
    /// <summary>SUBMITTED means still within the review deadline at <paramref name="now"/>; EXPIRED includes requests past it.</summary>
    Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, DateTimeOffset now, CancellationToken ct);
}
