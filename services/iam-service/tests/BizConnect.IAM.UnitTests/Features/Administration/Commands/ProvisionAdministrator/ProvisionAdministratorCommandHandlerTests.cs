using BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration.Commands.ProvisionAdministrator;

public sealed class ProvisionAdministratorCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private readonly FakeLedger _ledger = new();
    private readonly FakeLookups _lookups = new();
    private readonly FakeWelcomeSender _welcome = new();
    private readonly Guid _superAdmin;
    private readonly Guid _tenant = Guid.NewGuid();

    public ProvisionAdministratorCommandHandlerTests()
    {
        _superAdmin = _h.Accounts.Seed("sa@bizconnect.test").AccountId;
        _lookups.SuperAdmin = _superAdmin;
    }

    private ProvisionAdministratorCommand Command(Guid? commandId = null, Guid? creator = null, Guid? tenant = null) =>
        new(commandId ?? Guid.NewGuid(), tenant ?? _tenant, creator ?? _superAdmin, " AA@HiepHoi.vn ", "Trần Thị B");

    private Task<ProvisionAdministratorResult> Provision(ProvisionAdministratorCommand command) =>
        new ProvisionAdministratorCommandHandler(_ledger, _lookups, _h.Accounts, _h.Hasher, _h.Policy, _welcome, _h.Clock).Handle(command, default);

    [Fact]
    public async Task CreatesAdministratorAndSendsWelcome()
    {
        var result = await Provision(Command());

        var account = _h.Accounts.Accounts[result.AccountId];
        Assert.Equal("aa@hiephoi.vn", account.Email);
        Assert.Equal(AccountCreationSource.INVITATION, account.CreationSource);
        Assert.True(_h.Accounts.Credentials[result.AccountId].MustChangePassword);
        Assert.True(result.EmailAccepted);
        Assert.Equal("aa@hiephoi.vn", _welcome.LastEmail);
    }

    [Fact]
    public async Task ReplayReturnsSameAccountWithoutSecondEmail()
    {
        var command = Command();
        var first = await Provision(command);

        var replay = await Provision(command);

        Assert.Equal(first.AccountId, replay.AccountId);
        Assert.Equal(2, _h.Accounts.Accounts.Count);
        Assert.Equal(1, _welcome.Sent);
    }

    [Fact]
    public async Task ReusedCommandIdWithOtherDataIsRejected()
    {
        var command = Command();
        await Provision(command);

        await Expect.Failure(() => Provision(command with { DisplayName = "Người khác" }), "COMMAND_INTEGRITY_VIOLATION");
    }

    [Fact]
    public async Task OnlySuperAdminMayProvision()
    {
        var other = _h.Accounts.Seed("aa2@hiephoi.vn").AccountId;

        await Expect.Failure(() => Provision(Command(creator: other)), "FORBIDDEN");
        Assert.Null(_welcome.LastEmail);
    }

    [Fact]
    public Task RegisteredEmailIsNotReused()
    {
        _lookups.EmailTaken = true;

        return Expect.Failure(() => Provision(Command()), "EMAIL_ALREADY_REGISTERED");
    }

    [Fact]
    public Task TenantIsRequired() => Expect.Failure(() => Provision(Command(tenant: Guid.Empty)), "INVALID_TENANT_ACCESS_COMMAND");
}
