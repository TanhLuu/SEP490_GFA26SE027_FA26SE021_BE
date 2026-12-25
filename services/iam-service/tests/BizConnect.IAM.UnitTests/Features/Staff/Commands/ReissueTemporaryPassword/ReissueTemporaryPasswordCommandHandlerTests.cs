using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.ReissueTemporaryPassword;

/// <summary>
/// Only the original association can reissue credentials before the first sign-in.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReissueTemporaryPasswordCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<StaffAccountResult> Reissue(Guid account, Guid? tenant = null) =>
        new ReissueTemporaryPasswordCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Mfa,
            new MfaResetActions(H.Accounts, H.Mfa, new FakeLookups(), H.Hasher, H.Policy, new FakeWelcomeSender()), H.Hasher, H.Policy, H.Clock).Handle(new(account, _w.InTenant(tenant)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReissuesTemporaryPassword()
    {
        var created = await _w.CreateStaff();
        var first = H.StaffSender.LastPassword;

        Assert.True((await Reissue(created.AccountId)).EmailSent);
        Assert.NotEqual(first, H.StaffSender.LastPassword);
        Assert.Equal(2, H.Accounts.Credentials[created.AccountId].CredentialVersion);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OnlyBeforeFirstSignIn()
    {
        var created = await _w.CreateStaff();
        H.Accounts.Credentials[created.AccountId].MustChangePassword = false;

        await Expect.Failure(() => Reissue(created.AccountId), "STAFF_ALREADY_ACTIVATED");
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task WrongAssociation()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Reissue(created.AccountId, Guid.NewGuid()), "STAFF_ACCOUNT_NOT_FOUND");
    }
}
