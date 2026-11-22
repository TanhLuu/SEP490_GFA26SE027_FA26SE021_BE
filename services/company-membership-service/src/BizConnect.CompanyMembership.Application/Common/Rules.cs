using System.ComponentModel.DataAnnotations;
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

    public static void Page(int page, int size) => Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100, 400, "INVALID_PAGINATION");
}
