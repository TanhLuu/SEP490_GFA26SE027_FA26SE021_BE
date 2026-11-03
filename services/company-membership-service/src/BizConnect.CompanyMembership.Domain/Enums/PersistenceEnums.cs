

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

/// <summary>Who opened a verification case: the owner asking to change verified details, or the platform asking for
/// documents again.</summary>
public enum VerificationCaseKind
{
    CHANGE_REQUEST,
    REVERIFICATION
}

public enum VerificationCaseStatus
{
    AWAITING_OWNER,
    SUBMITTED,
    UNDER_REVIEW,
    APPROVED,
    REJECTED,
    CANCELLED
}

/// <summary>REVERIFICATION only: NOTICE keeps the company active; SUSPEND stops its activity while the case is open.</summary>
public enum VerificationSeverity
{
    NOTICE,
    SUSPEND
}

/// <summary>A purchased package term: PENDING until its invoice is paid, PAID once it counts, VOID when it never will.</summary>
public enum PackageSubscriptionStatus
{
    PENDING,
    PAID,
    VOID
}

public enum PackagePurchaseKind
{
    NEW_PURCHASE,
    RENEWAL
}

public enum KnowledgeDocumentStatus
{
    PROCESSING,
    ACTIVE,
    INACTIVE,
    FAILED
}

/// <summary>Who changed a company value: the owner (free values) or the platform's approval of a verification case.</summary>
public enum ProfileChangeSource
{
    OWNER_EDIT,
    CASE_APPROVED
}
