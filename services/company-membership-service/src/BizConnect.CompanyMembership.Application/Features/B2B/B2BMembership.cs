using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.B2B;
public sealed record B2BMembership(Guid MembershipId, Guid TenantId, Guid? PackageId, string Status, long SourceVersion, DateTimeOffset UpdatedAt, DateTimeOffset? LastCancelledAt = null);
