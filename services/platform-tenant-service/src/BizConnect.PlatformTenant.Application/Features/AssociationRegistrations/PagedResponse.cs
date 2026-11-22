namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public sealed record PagedResponse<T>(IReadOnlyCollection<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);
