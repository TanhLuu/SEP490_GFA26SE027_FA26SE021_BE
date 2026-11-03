using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record MembershipContext(Guid TenantId, Guid CompanyId, bool CompanyUsable, Guid? MembershipId, bool ActiveMembership, IReadOnlyList<Guid> MembershipPackageIds);
