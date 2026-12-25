using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.UpdateStaffEmail;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.UpdateStaffEmail;

/// <summary>
/// Correct an unused account within its association and replace its temporary password. Reject an existing
/// email.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateStaffEmailCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<StaffAccountResult> Update(Guid account, string email, Guid? tenant = null) =>
        new UpdateStaffEmailCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Mfa, H.Hasher, H.Policy, H.Clock).Handle(new(account,
            new UpdateStaffEmailRequest { Email = email, TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant ?? _w.Tenant }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CorrectsTheEmailAndReplacesTheTemporaryPassword()
    {
        var created = await _w.CreateStaff("staf@hiephoi.vn");
        var first = H.StaffSender.LastPassword;

        Assert.True((await Update(created.AccountId, "staff@hiephoi.vn")).EmailSent);

        Assert.Equal("staff@hiephoi.vn", H.Accounts.Accounts[created.AccountId].Email);
        Assert.NotEqual(first, H.StaffSender.LastPassword);
        Assert.Equal(2, H.Accounts.Credentials[created.AccountId].CredentialVersion);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OnlyBeforeTheFirstSignIn()
    {
        var created = await _w.CreateStaff();
        H.Accounts.Credentials[created.AccountId].MustChangePassword = false;

        await Expect.Failure(() => Update(created.AccountId, "new@hiephoi.vn"), "STAFF_ALREADY_ACTIVATED");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmailOfAnotherAccountIsRefused()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Update(created.AccountId, "aa@hiephoi.vn"), "EMAIL_ALREADY_REGISTERED");
        Assert.Equal("staff@hiephoi.vn", H.Accounts.Accounts[created.AccountId].Email);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaffOfAnotherAssociationIsNotFound()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Update(created.AccountId, "new@hiephoi.vn", Guid.NewGuid()), "STAFF_ACCOUNT_NOT_FOUND");
    }
}
