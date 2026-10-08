using MediatR;
namespace BizConnect.PlatformTenant.Application.Features.B2B;
public sealed record ReferralCapability(Guid TenantId, string CapabilityCode, bool IsEnabled, DateTimeOffset EvaluatedAt);
public interface IReferralCapabilityReader { Task<ReferralCapability> ReadAsync(Guid tenant, CancellationToken ct); }
public sealed record GetReferralCapabilityQuery(Guid TenantId) : IRequest<ReferralCapability>;
public sealed class ReferralCapabilityHandler(IReferralCapabilityReader reader) : IRequestHandler<GetReferralCapabilityQuery, ReferralCapability>
{
    public Task<ReferralCapability> Handle(GetReferralCapabilityQuery r, CancellationToken ct) => reader.ReadAsync(r.TenantId, ct);
}
