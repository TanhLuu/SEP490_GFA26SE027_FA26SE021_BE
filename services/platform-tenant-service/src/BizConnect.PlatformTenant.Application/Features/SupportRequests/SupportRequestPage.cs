using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;

public sealed record SupportRequestPage(IReadOnlyList<SupportRequest> Items, int TotalCount);
