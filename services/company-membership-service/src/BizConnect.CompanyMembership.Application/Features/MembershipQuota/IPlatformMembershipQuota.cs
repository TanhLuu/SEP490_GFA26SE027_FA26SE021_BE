using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota;
public interface IPlatformMembershipQuota
{
    Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct);
    /// <summary>Whether the association's platform plan includes the AI assistant and it is switched on. How many
    /// questions a member gets is decided only by the association's membership package.</summary>
    Task<bool> AiAssistantEnabledAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");
}
