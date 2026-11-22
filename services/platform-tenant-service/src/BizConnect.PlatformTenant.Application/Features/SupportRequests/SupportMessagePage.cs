namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public sealed record SupportMessagePage(IReadOnlyList<SupportMessageView> Items, int Page, int PageSize, int Total);
