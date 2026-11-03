using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.UpdateMyProfile;
using BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts;

public sealed class ProfileTests
{
    private readonly IamHarness _h = new();

    private Task<AccountProfile> Get(Guid account) => new GetMyProfileQueryHandler(_h.Accounts, _h.AccountActions()).Handle(new(account), default);

    private Task<AccountProfile> Update(Guid account, string name, string? phone = null) =>
        new UpdateMyProfileCommandHandler(_h.Accounts, _h.AccountActions(), _h.Clock).Handle(new(account, new UpdateProfileRequest { DisplayName = name, Phone = phone }), default);

    // FN-005-01 View personal profile
    [Fact, UnitCase("FN-005-01", "UTCID01", "N", Pre = "Self-registered ACTIVE account", Input = "my profile", Return = "Email, status ACTIVE, role BUSINESS_OWNER")]
    public async Task FN005_01_UTCID01_SelfRegisteredIsBusinessOwner()
    {
        var account = _h.Accounts.Seed();

        var profile = await Get(account.AccountId);

        Assert.Equal(account.Email, profile.Email);
        Assert.Equal("BUSINESS_OWNER", profile.OnboardingRole);
    }

    [Fact, UnitCase("FN-005-01", "UTCID02", "N", Pre = "Invited account provisioned as association administrator", Input = "my profile", Return = "Role ASSOCIATION_ADMIN")]
    public async Task FN005_01_UTCID02_ProvisionedAdminIsAssociationAdmin()
    {
        var account = _h.Accounts.Seed(source: AccountCreationSource.INVITATION);
        _h.Accounts.ProvisionedAdmins.Add(account.AccountId);

        Assert.Equal("ASSOCIATION_ADMIN", (await Get(account.AccountId)).OnboardingRole);
    }

    [Fact, UnitCase("FN-005-01", "UTCID03", "A", Pre = "No account", Input = "random account id", Return = "No profile", Exception = "IamException ACCOUNT_NOT_FOUND")]
    public Task FN005_01_UTCID03_UnknownAccount() => Expect.Failure(() => Get(Guid.NewGuid()), "ACCOUNT_NOT_FOUND");

    // FN-005-02 Update personal profile
    [Fact, UnitCase("FN-005-02", "UTCID01", "N", Pre = "ACTIVE account", Input = "name ' Lê Văn C '; phone 0987654321", Return = "Name trimmed; phone saved")]
    public async Task FN005_02_UTCID01_UpdatesProfile()
    {
        var profile = await Update(_h.Accounts.Seed().AccountId, " Lê Văn C ", "0987654321");

        Assert.Equal("Lê Văn C", profile.DisplayName);
        Assert.Equal("0987654321", profile.Phone);
    }

    [Fact, UnitCase("FN-005-02", "UTCID02", "A", Pre = "SUSPENDED account", Input = "new name", Return = "Unchanged", Exception = "IamException ACCOUNT_NOT_ELIGIBLE")]
    public Task FN005_02_UTCID02_SuspendedCannotEdit() => Expect.Failure(() => Update(_h.Accounts.Seed(status: AccountStatus.SUSPENDED).AccountId, "Lê Văn C"), "ACCOUNT_NOT_ELIGIBLE");

    [Fact, UnitCase("FN-005-02", "UTCID03", "B", Pre = "ACTIVE account", Input = "name of 151 characters (max 150)", Return = "Unchanged", Exception = "IamException INVALID_DISPLAY_NAME")]
    public Task FN005_02_UTCID03_NameOver150IsRejected() => Expect.Failure(() => Update(_h.Accounts.Seed().AccountId, new string('a', 151)), "INVALID_DISPLAY_NAME");
}
