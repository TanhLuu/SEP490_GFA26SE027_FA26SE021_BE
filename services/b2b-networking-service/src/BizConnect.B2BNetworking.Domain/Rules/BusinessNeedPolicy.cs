using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class BusinessNeedPolicy
{
    public static Guid[] Validate(BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes)
    {
        if (string.IsNullOrWhiteSpace(details.Title) || details.Title.Trim().Length > 250 ||
            string.IsNullOrWhiteSpace(details.Description) || details.Description.Trim().Length > 4000 || details.Title.Any(char.IsControl) || details.Description.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) || !DomainEnum.TryParse<NeedType>(details.NeedType, out _))
            throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
        details.Trade?.Normalize();
        var normalized = scopes.Distinct().Order().ToArray();
        if (normalized.Contains(Guid.Empty) || scopes.Count > 100 ||
            normalized.Length == 0)
            throw new BusinessNeedRuleViolation("INVALID_NEED_SCOPES");
        return normalized;
    }

    // Only active posts shared by active members of an explicit association can be discovered.
    public static bool IsDisplayEnded(BusinessNeedStatus status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        status is BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED && expiresAt.HasValue && expiresAt <= now;
    public static BusinessNeedStatus EffectiveStatus(BusinessNeedStatus status, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        IsDisplayEnded(status, expiresAt, now) ? BusinessNeedStatus.CLOSED : status;
    public static bool CanDiscover(BusinessNeedStatus status, bool companyActive, bool matchingScope,
        bool callerMember, bool ownerMember) =>
        status == BusinessNeedStatus.ACTIVE && companyActive && matchingScope && callerMember && ownerMember;

}
