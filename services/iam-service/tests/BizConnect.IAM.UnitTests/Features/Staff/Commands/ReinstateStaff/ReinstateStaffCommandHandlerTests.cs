using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.ReinstateStaff;

public sealed class ReinstateStaffCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task Reinstate(Guid account) =>
        new ReinstateStaffCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Clock)
            .Handle(new(account, new ReinstateStaffRequest { RoleId = _w.Editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _w.Tenant }), default);

    [Fact]
    public Task OnlyFormerStaff() => Expect.Failure(() => Reinstate(H.Accounts.Seed("outsider@abc.vn").AccountId), "STAFF_ACCOUNT_NOT_FOUND");

    [Fact]
    public async Task ActiveStaffIsNotDuplicated()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Reinstate(created.AccountId), "ROLE_ALREADY_ASSIGNED");
    }
}
