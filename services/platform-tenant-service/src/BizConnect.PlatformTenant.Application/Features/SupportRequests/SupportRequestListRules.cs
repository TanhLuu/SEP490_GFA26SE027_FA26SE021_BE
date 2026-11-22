using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public static class SupportRequestListRules
{
    public static void Validate(SupportRequestFilter? filter)
    {
        if (filter?.Status is { } status && !Enum.IsDefined(status))
            throw new ApplicationValidationException("Invalid support status.");
        if (filter?.Channel is { } channel && channel is not (SupportChannel.AA_TO_SA or SupportChannel.BUSINESS_TO_SA))
            throw new ApplicationValidationException("This channel belongs to association support.");
        PaginationRules.Search(filter?.Search);
    }
}
