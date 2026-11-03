using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public static class Rules
{
    public static void Require(bool allowed, int status, string code)
    {
        if (!allowed)
            throw new BusinessException(status, code);
    }

    public static void Version(long actual, long? expected)
    {
        Require(expected is >= 0, 400, "VERSION_REQUIRED");
        Require(actual == expected, 409, "CONCURRENCY_CONFLICT");
    }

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
    public static void Page(int page, int size) => Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100, 400, "INVALID_PAGINATION");
}
