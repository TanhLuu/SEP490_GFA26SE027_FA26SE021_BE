using BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Queries.GetStaffAccount;

public sealed class GetStaffAccountQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    [Fact]
    public async Task ShowsStaffDetail()
    {
        var created = await _w.CreateStaff();

        var detail = await new GetStaffAccountQueryHandler(H.Rbac, H.Accounts, _w.Staff).Handle(new(created.AccountId, _w.InTenant()), default);

        Assert.True(detail.AwaitingFirstPassword);
        Assert.Single(detail.Assignments);
        Assert.Equal("COMMUNITY_CONTENT_MANAGE", Assert.Single(detail.Permissions).Code);
    }
}
