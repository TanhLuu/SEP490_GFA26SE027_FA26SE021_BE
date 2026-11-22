

namespace BizConnect.CompanyMembership.Domain.Enums;

/// <summary>Who changed a company value: the owner (free values) or the platform's approval of a verification case.</summary>
public enum ProfileChangeSource
{
    OWNER_EDIT,
    CASE_APPROVED
}
