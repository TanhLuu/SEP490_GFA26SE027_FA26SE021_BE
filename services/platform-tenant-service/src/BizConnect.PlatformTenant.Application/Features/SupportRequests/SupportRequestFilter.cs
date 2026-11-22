using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportRequestFilter(string? Search = null, SupportRequestStatus? Status = null, SupportChannel? Channel = null);
