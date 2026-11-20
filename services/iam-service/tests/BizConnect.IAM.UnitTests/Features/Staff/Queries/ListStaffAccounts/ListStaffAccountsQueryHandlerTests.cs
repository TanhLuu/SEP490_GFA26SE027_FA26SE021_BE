using BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Queries.ListStaffAccounts;

public sealed class ListStaffAccountsQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    [Fact]
    public async Task StaffListIsPaged()
    {
        await _w.CreateStaff();
        await _w.CreateStaff("staff2@hiephoi.vn");

        var page = await new ListStaffAccountsQueryHandler(H.Rbac, _w.Staff).Handle(new(_w.InTenant(), null, 1, 1), default);

        Assert.Single(page.Items);
        Assert.True(page.Total >= 2);
    }

    [Fact]
    public Task PageZeroIsRejected() =>
        Expect.Failure(() => new ListStaffAccountsQueryHandler(H.Rbac, _w.Staff).Handle(new(_w.InTenant(), null, 0, 20), default), "INVALID_PAGINATION");
}
