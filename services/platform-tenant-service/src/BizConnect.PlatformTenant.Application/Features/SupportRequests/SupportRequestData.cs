using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;

public sealed record SupportRequestData(SupportRequest Request, string? RecipientName = null);
