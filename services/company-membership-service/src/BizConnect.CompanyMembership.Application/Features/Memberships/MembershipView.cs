using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;

/// <summary>API shape of <see cref="Membership"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record MembershipView(Guid MembershipId, Guid TenantId, Guid CompanyId, Guid? PackageId, MembershipSourceType SourceType, Guid? SourceId, MembershipStatus Status, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, DateTimeOffset? ActivatedAt, Guid? BillingInvoiceId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version)
{
    public static MembershipView From(Membership x) => new(x.MembershipId, x.TenantId, x.CompanyId, x.PackageId, x.SourceType, x.SourceId, x.Status, x.StartsAt, x.EndsAt, x.ActivatedAt, x.BillingInvoiceId, x.CreatedAt, x.UpdatedAt, x.Version);
}
