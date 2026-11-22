using BizConnect.CompanyMembership.Application.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Common;

internal static class Expect
{
    internal static async Task<BusinessException> Failure(Func<Task> act, string code, int? status = null)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(act);
        Assert.Equal(code, error.Code);
        if (status is { } expected)
            Assert.Equal(expected, error.Status);
        return error;
    }
}
