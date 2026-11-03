using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PagedLists;
public static class PagedListRules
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

    public static void Support(SupportRequestFilter? filter)
    {
        if (filter?.Status is { } status && !Enum.IsDefined(status))
            throw new ApplicationValidationException("Invalid support status.");
        if (filter?.Channel is { } channel && channel is not (SupportChannel.AA_TO_SA or SupportChannel.BUSINESS_TO_SA))
            throw new ApplicationValidationException("This channel belongs to association support.");
        Search(filter?.Search);
    }
}
