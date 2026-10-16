namespace BizConnect.CompanyMembership.Domain.Enums;

// Closed values are stored as canonical strings and enforced by database CHECKs.
public enum CompanyStatus
{
    PENDING_VERIFICATION,
    ACTIVE,
    SUSPENDED,
    DEACTIVATED
}

public enum ActiveStatus
{
    ACTIVE,
    INACTIVE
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
    APPROVED,
    REJECTED,
    WITHDRAWN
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

public enum PromotionDiscountType
{
    PERCENT,
    AMOUNT
}
