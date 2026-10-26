using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Enums;

public enum SupportChannel { AA_TO_SA, BUSINESS_TO_AA, BUSINESS_TO_SA }

public enum SupportCategory
{
    ACCOUNT_ACCESS,
    ASSOCIATION_PROFILE,
    PLATFORM_SUBSCRIPTION,
    PLATFORM_SUBSCRIPTION_PAYMENT,
    COMPANY_PROFILE,
    COMPANY_REGISTRATION,
    MEMBERSHIP_APPLICATION,
    MEMBERSHIP_RENEWAL,
    MEMBERSHIP_FEE_PAYMENT,
    MEMBERSHIP_BENEFIT,
    ASSOCIATION_EVENT,
    EVENT_FEE_PAYMENT,
    PLATFORM_TECHNICAL,
    ASSOCIATION_TECHNICAL,
    PLATFORM_OTHER,
    ASSOCIATION_OTHER
}

public enum SupportObjectType { ACCOUNT, TENANT, COMPANY, SUBSCRIPTION, INVOICE, MEMBERSHIP_APPLICATION, MEMBERSHIP, EVENT, NONE }

/// <summary>Responsibility is fixed in code. A support ticket never delegates another role's business authority.</summary>
public static class SupportRouting
{
    public static SupportCategory Parse(string? code)
    {
        if (code is null || !Enum.TryParse<SupportCategory>(code, out var value) || !Enum.IsDefined(value) || value.ToString() != code)
            throw new DomainValidationException("Select a valid support category.");
        return value;
    }

    public static SupportChannel Channel(Guid? companyId, Guid? recipientTenantId) => companyId is null
        ? SupportChannel.AA_TO_SA : recipientTenantId is null ? SupportChannel.BUSINESS_TO_SA : SupportChannel.BUSINESS_TO_AA;

    public static bool Allows(SupportCategory category, SupportChannel channel) => category switch
    {
        SupportCategory.ACCOUNT_ACCESS or SupportCategory.PLATFORM_TECHNICAL or SupportCategory.PLATFORM_OTHER =>
            channel is SupportChannel.AA_TO_SA or SupportChannel.BUSINESS_TO_SA,
        SupportCategory.ASSOCIATION_PROFILE or SupportCategory.PLATFORM_SUBSCRIPTION or SupportCategory.PLATFORM_SUBSCRIPTION_PAYMENT =>
            channel == SupportChannel.AA_TO_SA,
        SupportCategory.COMPANY_PROFILE or SupportCategory.COMPANY_REGISTRATION => channel == SupportChannel.BUSINESS_TO_SA,
        SupportCategory.MEMBERSHIP_APPLICATION or SupportCategory.MEMBERSHIP_RENEWAL or SupportCategory.MEMBERSHIP_FEE_PAYMENT or
        SupportCategory.MEMBERSHIP_BENEFIT or SupportCategory.ASSOCIATION_EVENT or SupportCategory.EVENT_FEE_PAYMENT or
        SupportCategory.ASSOCIATION_TECHNICAL or SupportCategory.ASSOCIATION_OTHER => channel == SupportChannel.BUSINESS_TO_AA,
        _ => false
    };

    public static void EnsureAllowed(SupportCategory category, SupportChannel channel)
    {
        if (!Allows(category, channel)) throw new DomainValidationException("This issue must be sent to the responsible support recipient.");
    }

    public static SupportObjectType ObjectType(SupportCategory category) => category switch
    {
        SupportCategory.ACCOUNT_ACCESS => SupportObjectType.ACCOUNT,
        SupportCategory.ASSOCIATION_PROFILE => SupportObjectType.TENANT,
        SupportCategory.COMPANY_PROFILE or SupportCategory.COMPANY_REGISTRATION => SupportObjectType.COMPANY,
        SupportCategory.PLATFORM_SUBSCRIPTION => SupportObjectType.SUBSCRIPTION,
        SupportCategory.PLATFORM_SUBSCRIPTION_PAYMENT or SupportCategory.MEMBERSHIP_FEE_PAYMENT or SupportCategory.EVENT_FEE_PAYMENT => SupportObjectType.INVOICE,
        SupportCategory.MEMBERSHIP_APPLICATION => SupportObjectType.MEMBERSHIP_APPLICATION,
        SupportCategory.MEMBERSHIP_RENEWAL or SupportCategory.MEMBERSHIP_BENEFIT => SupportObjectType.MEMBERSHIP,
        SupportCategory.ASSOCIATION_EVENT => SupportObjectType.EVENT,
        _ => SupportObjectType.NONE
    };
}
