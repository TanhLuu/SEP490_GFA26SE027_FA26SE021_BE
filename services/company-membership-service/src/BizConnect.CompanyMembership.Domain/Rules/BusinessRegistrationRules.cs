using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Domain.Rules;

public static class BusinessRegistrationRules
{
    // Legacy REJECTED dossiers can still be corrected; new reviews only approve or request supplementation.
    public static bool Editable(BusinessRegistrationStatus status) => status is BusinessRegistrationStatus.DRAFT or BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.REJECTED;

    public static bool Transition(BusinessRegistrationStatus from, BusinessRegistrationStatus to) => (from, to) switch
    {
        (BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW) => true,
        (BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO or BusinessRegistrationStatus.APPROVED) => true,
        (BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED) => true,
        (BusinessRegistrationStatus.REJECTED, BusinessRegistrationStatus.SUBMITTED) => true,
        _ => false
    };
}
