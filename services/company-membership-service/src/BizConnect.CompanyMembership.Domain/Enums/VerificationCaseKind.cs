

namespace BizConnect.CompanyMembership.Domain.Enums;

/// <summary>Who opened a verification case: the owner asking to change verified details, or the platform asking for
/// documents again.</summary>
public enum VerificationCaseKind
{
    CHANGE_REQUEST,
    REVERIFICATION
}
