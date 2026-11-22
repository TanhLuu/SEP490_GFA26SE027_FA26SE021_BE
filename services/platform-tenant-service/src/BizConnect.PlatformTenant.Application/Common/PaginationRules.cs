namespace BizConnect.PlatformTenant.Application.Common;
public static class PaginationRules
{
    public static void Page(int page, int size)
    {
        if (page < 1 || size is < 1 or > 100)
            throw new ApplicationValidationException("Page >= 1 and pageSize between 1 and 100 are required.");
    }

    public static void Search(string? search)
    {
        if (search?.Trim()is { Length: > 200 })
            throw new ApplicationValidationException("Search must be at most 200 characters.");
    }
}
