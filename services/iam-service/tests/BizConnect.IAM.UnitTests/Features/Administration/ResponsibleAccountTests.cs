using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount;
using BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdmins;
using BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Administration;

/// <summary>Who currently represents a company or administers an association, and handing that account over.</summary>
public sealed class ResponsibleAccountTests
{
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;
    private readonly FakeLookups _lookups = new();
    private readonly FakeWelcomeSender _welcome = new();
    private readonly FakeRoleHolders _holders = new();

    public ResponsibleAccountTests() => _sa = new FakeCurrent(_h.Accounts.Seed("sa@bizconnect.test").AccountId, Guid.NewGuid());

    private void Grant(string permission) => _h.Authorization.Allow(permission, new(ScopeType.PLATFORM, null));

    private Task<IReadOnlyList<CompanyOwnerContact>> Owners(Guid company, FakeOwnerLookup? lookup = null) =>
        new ListCompanyOwnersQueryHandler(lookup ?? new FakeOwnerLookup(), _h.Authorization, _sa).Handle(new ListCompanyOwnersQuery(company), default);

    private Task<AccountHandoverResult> HandOver(Guid id, string reason = "Người đại diện nghỉ việc") =>
        new HandOverAccountCommandHandler(new FakeLedger(), _lookups, _h.Accounts, new FakeAdminStore(_h.Accounts), _h.Hasher, _h.Policy,
                _welcome, _h.Authorization, _sa, _h.AccountActions(), _h.Clock)
            .Handle(new(id, new AccountHandoverRequest { Reason = reason, Email = "new@abc.vn", DisplayName = "Người mới", Version = 0 }), default);

    // FN-008-01 Look up current representative and administrator
    [Fact, UnitCase("FN-008-01", "UTCID01", "N", Pre = "SA may read accounts; company C1 has one owner", Input = "owners of C1", Return = "Owner contact ceo@abc.vn")]
    public async Task FN008_01_UTCID01_ListsCompanyOwner()
    {
        Grant("iam.accounts.read");
        var company = Guid.NewGuid();
        var lookup = new FakeOwnerLookup();
        lookup.Owners[company] = [new CompanyOwnerAccount(Guid.NewGuid(), "ceo@abc.vn", "Phạm Văn D", "0901234567", "ACTIVE", null)];

        Assert.Equal("ceo@abc.vn", Assert.Single(await Owners(company, lookup)).Email);
    }

    [Fact, UnitCase("FN-008-01", "UTCID02", "A", Pre = "Caller may not read accounts", Input = "owners of C1", Return = "No data", Exception = "IamException FORBIDDEN")]
    public Task FN008_01_UTCID02_NeedsReadPermission() => Expect.Failure(() => Owners(Guid.NewGuid()), "FORBIDDEN");

    // FN-008-02 Hand over the responsible account
    [Fact, UnitCase("FN-008-02", "UTCID01", "N", Pre = "SA may manage accounts; owner account SUSPENDED", Input = "hand over to new@abc.vn with a reason",
        Return = "Same account now new@abc.vn, PENDING_VERIFICATION, must change password; old sessions revoked; welcome sent", Log = "AccountHandedOver")]
    public async Task FN008_02_UTCID01_HandsOverLockedAccount()
    {
        Grant("iam.accounts.manage");
        var owner = _h.Accounts.Seed("ceo@abc.vn", status: AccountStatus.SUSPENDED);

        await HandOver(owner.AccountId);

        Assert.Equal("new@abc.vn", owner.Email);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, owner.Status);
        Assert.Null(owner.EmailVerifiedAt);
        Assert.True(_h.Accounts.Credentials[owner.AccountId].MustChangePassword);
        Assert.Contains(owner.AccountId, _h.Accounts.SessionRevocations);
        Assert.Equal("new@abc.vn", _welcome.LastEmail);
    }

    [Fact, UnitCase("FN-008-02", "UTCID03", "A", Pre = "Caller may not manage accounts", Input = "hand over", Return = "Unchanged", Exception = "IamException FORBIDDEN")]
    public Task FN008_02_UTCID03_NeedsManagePermission() => Expect.Failure(() => HandOver(_h.Accounts.Seed("ceo@abc.vn").AccountId), "FORBIDDEN");

    [Fact, UnitCase("FN-008-02", "UTCID04", "A", Pre = "SA may manage accounts", Input = "hand over with an empty reason", Return = "Unchanged", Exception = "IamException ADMIN_REASON_REQUIRED")]
    public Task FN008_02_UTCID04_ReasonIsRequired()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => HandOver(_h.Accounts.Seed("ceo@abc.vn").AccountId, ""), "ADMIN_REASON_REQUIRED");
    }

    [Fact, UnitCase("FN-008-02", "UTCID05", "A", Pre = "Target is a Super Admin", Input = "hand over", Return = "Unchanged", Exception = "IamException SUPER_ADMIN_HANDOVER_FORBIDDEN")]
    public async Task FN008_02_UTCID05_SuperAdminIsNeverHandedOver()
    {
        Grant("iam.accounts.manage");
        var other = _h.Accounts.Seed("sa2@bizconnect.test");
        _lookups.SuperAdmin = other.AccountId;

        await Expect.Failure(() => HandOver(other.AccountId), "SUPER_ADMIN_HANDOVER_FORBIDDEN");
        Assert.Equal("sa2@bizconnect.test", other.Email);
    }

    private SystemRoleAssignmentService SystemRoles() => new(_h.Rbac, _h.Accounts, _h.Clock, _h.LastAdmin);

    [Fact, UnitCase("FN-008-02", "UTCID06", "A", Pre = "SA may manage accounts", Input = "hand over to 'not-an-email'", Return = "Unchanged", Exception = "IamException INVALID_EMAIL")]
    public Task FN008_02_UTCID06_RecipientEmailMustBeValid()
    {
        Grant("iam.accounts.manage");
        return Expect.Failure(() => new HandOverAccountCommandHandler(new FakeLedger(), _lookups, _h.Accounts, new FakeAdminStore(_h.Accounts), _h.Hasher, _h.Policy,
                _welcome, _h.Authorization, _sa, _h.AccountActions(), _h.Clock)
            .Handle(new(Guid.NewGuid(), new AccountHandoverRequest { Reason = "x", Email = "not-an-email", DisplayName = "Người mới", Version = 0 }), default), "INVALID_EMAIL");
    }

    [Fact, UnitCase("FN-008-02", "UTCID07", "A", Pre = "Target account still PENDING_VERIFICATION", Input = "grant ASSOCIATION_ADMIN", Return = "No role", Exception = "IamException ACCOUNT_NOT_ELIGIBLE")]
    public Task FN008_02_UTCID07_UnverifiedAccountCannotHoldRole()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var holder = _h.Accounts.Seed("pending@hiephoi.vn", status: AccountStatus.PENDING_VERIFICATION, verified: false);
        return Expect.Failure(() => SystemRoles().GrantAsync(new SystemRoleGrant(holder.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT)),
            "ACCOUNT_NOT_ELIGIBLE");
    }

    [Fact, UnitCase("FN-008-02", "UTCID02", "N", Pre = "Previous administrator holds ASSOCIATION_ADMIN", Input = "revoke with reason 'Bàn giao' (association event)", Return = "Role REVOKED",
        Log = "SystemRoleAssignmentRevoked")]
    public async Task FN008_02_UTCID02_RevokesPreviousAdministrator()
    {
        var role = _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var assignment = _h.Rbac.Assign(_h.Accounts.Seed("old-admin@hiephoi.vn").AccountId, role, ScopeType.TENANT, Guid.NewGuid());

        await SystemRoles().RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Bàn giao");

        Assert.Equal(RoleAssignmentStatus.REVOKED, assignment.Status);
    }
}
