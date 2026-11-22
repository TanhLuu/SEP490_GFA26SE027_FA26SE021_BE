using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiContext;
// Only owning-service versions and public profile fields cross the boundary.
public sealed record AiMembershipSnapshot(Guid TenantId, Guid CompanyId, Guid MembershipId, long CompanyVersion, long MembershipVersion, bool Eligible, string? DisplayName, string? Description, IReadOnlyList<string> Industries);
