using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.B2B.Queries.GetReferralCapability;
public sealed record GetReferralCapabilityQuery(Guid TenantId) : IRequest<ReferralCapability>;
