using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public sealed record AiAssistantAccountSnapshot(Guid TenantId, string ExternalActorId, Guid CompanyId, DateTimeOffset ObservedAt, string MembershipStatus, DateTimeOffset? MembershipEndsAt, string? PackageName, string? MembershipFeeStatus, DateTimeOffset? PackageEndsAt = null, IReadOnlyList<AiAssistantPackageOffer>? Packages = null);
