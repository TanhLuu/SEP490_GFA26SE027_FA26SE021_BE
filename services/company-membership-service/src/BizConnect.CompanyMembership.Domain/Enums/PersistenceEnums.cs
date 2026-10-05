namespace BizConnect.CompanyMembership.Domain.Enums;

// Closed values are stored as canonical strings and enforced by database CHECKs.
public enum CompanyStatus
{
    PENDING_VERIFICATION,
    ACTIVE,
    SUSPENDED,
    DEACTIVATED
}

public enum ContactType
{
    EMAIL,
    PHONE,
    ADDRESS,
    WEBSITE,
    OTHER
}

public enum VisibilityLevel
{
    PUBLIC,
    ASSOCIATION_MEMBERS,
    CONNECTED_ONLY,
    PRIVATE
}

public enum ActiveStatus
{
    ACTIVE,
    INACTIVE
}

public enum ProfileItemStatus
{
    ACTIVE,
    ARCHIVED
}

public enum MarketType
{
    DOMESTIC_REGION,
    COUNTRY,
    EXPORT_MARKET
}

public enum VisibilityResourceType
{
    PROFILE,
    CONTACT,
    PRODUCT_SERVICE,
    CAPABILITY
}

public enum BusinessRegistrationStatus
{
    DRAFT,
    SUBMITTED,
    UNDER_REVIEW,
    NEED_MORE_INFO,
    APPROVED,
    REJECTED
}

public enum MembershipApplicationStatus
{
    DRAFT,
    SUBMITTED,
    NEED_MORE_INFO,
    APPROVED,
    REJECTED,
    WITHDRAWN
}

public enum InformationRequestStatus
{
    OPEN,
    RESPONDED,
    CLOSED
}

public enum MembershipInvitationStatus
{
    PENDING,
    ACCEPTED,
    DECLINED,
    CANCELLED,
    EXPIRED
}

public enum MembershipSourceType
{
    APPLICATION,
    INVITATION,
    ADMIN_IMPORT
}

public enum MembershipStatus
{
    PENDING_FEE,
    ACTIVE,
    SUSPENDED,
    EXPIRED,
    CANCELLED
}

public enum MembershipChangeRequestType
{
    UPGRADE_TIER,
    DOWNGRADE_TIER,
    LEAVE_ASSOCIATION,
    REACTIVATE
}

public enum MembershipChangeRequestStatus
{
    PENDING,
    APPROVED,
    REJECTED,
    CANCELLED
}

public enum OrganizationUnitStatus
{
    ACTIVE,
    INACTIVE,
    ARCHIVED
}

public enum OrganizationUnitMembershipStatus
{
    ACTIVE,
    LEFT
}

public enum InboxStatus
{
    PENDING,
    PROCESSED,
    FAILED
}

public enum OutboxStatus
{
    PENDING,
    PUBLISHED,
    FAILED
}

public enum MemberOfferStatus
{
    DRAFT,
    ACTIVE,
    EXPIRED,
    ARCHIVED
}

public enum RequirementType
{
    INFORMATION,
    DOCUMENT
}
