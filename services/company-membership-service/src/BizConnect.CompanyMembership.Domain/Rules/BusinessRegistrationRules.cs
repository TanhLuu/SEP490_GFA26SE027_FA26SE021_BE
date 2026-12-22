using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class BusinessRegistrationRules
{
    public static bool Editable(BusinessRegistrationStatus status) => status is BusinessRegistrationStatus.DRAFT or BusinessRegistrationStatus.NEED_MORE_INFO;

    /// <summary>A registration that is not approved yet can be withdrawn by its applicant, or by the platform when the
    /// identity was misused. Incomplete dossiers are returned for more information instead.</summary>
    public static bool Cancellable(BusinessRegistrationStatus status) => status is BusinessRegistrationStatus.DRAFT or BusinessRegistrationStatus.SUBMITTED or BusinessRegistrationStatus.NEED_MORE_INFO;

    public static bool Transition(BusinessRegistrationStatus from, BusinessRegistrationStatus to) => (from, to) switch
    {
        (BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED) => true,
        (BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED) => true,
        _ => false
    };
}
