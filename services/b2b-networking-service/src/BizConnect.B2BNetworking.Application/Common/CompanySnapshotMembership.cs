using MediatR;

namespace BizConnect.B2BNetworking.Application.Common;

public sealed record CompanySnapshotMembership(Guid MembershipId, Guid TenantId, Guid? PackageId, string Status, long SourceVersion, DateTimeOffset UpdatedAt, DateTimeOffset? LastCancelledAt = null);
