using BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.UpdateMyProfile;

/// <summary>
/// Only an active account may update its own profile.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateMyProfileCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<AccountProfile> Update(Guid account, string name, string? phone = null) =>
        new UpdateMyProfileCommandHandler(_h.Accounts, _h.AccountActions(), _h.Clock).Handle(new(account, new UpdateProfileRequest { DisplayName = name, Phone = phone }), default);

    [Fact]
    public async Task UpdatesProfile()
    {
        var profile = await Update(_h.Accounts.Seed().AccountId, " Lê Văn C ", "0987654321");

        Assert.Equal("Lê Văn C", profile.DisplayName);
        Assert.Equal("0987654321", profile.Phone);
    }

    [Fact]
    public Task SuspendedCannotEdit() => Expect.Failure(() => Update(_h.Accounts.Seed(status: AccountStatus.SUSPENDED).AccountId, "Lê Văn C"), "ACCOUNT_NOT_ELIGIBLE");
}
