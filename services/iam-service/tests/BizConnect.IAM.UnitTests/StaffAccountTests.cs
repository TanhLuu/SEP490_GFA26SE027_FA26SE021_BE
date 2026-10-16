using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class StaffAccountTests
{
    private sealed class Hasher : IPasswordHasher
    {
        public string Algorithm => "TEST_ONLY";
        public string HashPassword(string password) => "hash:" + password;
        public PasswordVerification Verify(string hash, string password) => hash == HashPassword(password) ? PasswordVerification.Success : PasswordVerification.Failed;
    }
    private sealed class Sender : IStaffWelcomeMessageSender
    {
        public List<(string Email, string Role, string Password)> Sent { get; } = [];
        public Task<bool> SendStaffWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string roleName,
            string creatorDisplayName, string temporaryPassword, CancellationToken ct)
        { Sent.Add((email, roleName, temporaryPassword)); return Task.FromResult(true); }
    }
    private sealed class Scenario
    {
        public Guid Actor = Guid.NewGuid(), Tenant = Guid.NewGuid();
        public readonly Role Admin = new() { RoleId = Guid.NewGuid(), Code = "ASSOCIATION_ADMIN", Name = "Admin", RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE };
        public readonly Role Custom;
        public readonly AccountRoleAssignment Authority;
        public readonly List<Account> Accounts = [];
        public readonly List<PasswordCredential> Credentials = [];
        public readonly List<AccountSecurityState> States = [];
        public readonly List<AccountRoleAssignment> Assignments = [];
        public readonly List<string> Events = [];
        public int RevokedSessions;
        public bool CanRead = true;
        public readonly Sender Mail = new();
        public readonly StaffAccountService Service;
        public Scenario()
        {
            Custom = new() { RoleId = Guid.NewGuid(), Code = "EVENT_STAFF", Name = "Nhân sự sự kiện", RoleType = RoleType.CUSTOM,
                OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = Tenant, Status = RoleStatus.ACTIVE };
            Authority = new() { AccountId = Actor, RoleId = Admin.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = Tenant,
                Status = RoleAssignmentStatus.ACTIVE, EffectiveFrom = DateTimeOffset.UtcNow.AddMinutes(-1) };
            Accounts.Add(new() { AccountId = Actor, Email = "admin@example.test", DisplayName = "Quản trị", Status = AccountStatus.ACTIVE });
            var permission = new Permission { Code = "iam.role_assignments.manage", Name = "Manage", ServiceName = "iam-service", Status = PermissionStatus.ACTIVE };
            var store = InitialPasswordTests.Port.Create<IAuthorizationStore>((m, a) => m.Name switch
            {
                "TransactionAsync" => a[0]!.GetType().GetMethod("Invoke")!.Invoke(a[0], [a[1]]),
                "PathsAsync" => Task.FromResult<IReadOnlyList<AuthorizationPath>>([new(Authority, Admin, permission, [ScopeType.TENANT])]),
                "RoleAsync" => Task.FromResult<Role?>((Guid)a[0]! == Custom.RoleId ? Custom : null),
                "RolePermissionsAsync" => Task.FromResult<IReadOnlyList<PermissionView>>([]),
                "AssignmentsAsync" => Task.FromResult(Page((Scope)a[0]!, (Guid?)a[1])),
                "ActiveAssignmentAsync" => Task.FromResult(Assignments.SingleOrDefault(x => x.AccountId == (Guid)a[0]! && x.Status == RoleAssignmentStatus.ACTIVE)),
                "ExpireAssignmentsAsync" => Task.CompletedTask,
                "Add" when a[0] is AccountRoleAssignment assignment => Add(assignment),
                _ => throw new InvalidOperationException("Unexpected authorization store call " + m.Name)
            });
            var accounts = InitialPasswordTests.Port.Create<IAccountLifecycleStore>((m, a) => m.Name switch
            {
                "FindByEmailAsync" => Task.FromResult(Accounts.SingleOrDefault(x => x.Email == (string)a[0]!)),
                "FindAccountAsync" or "LockAccountAsync" => Task.FromResult(Accounts.SingleOrDefault(x => x.AccountId == (Guid)a[0]!)),
                "CredentialAsync" => Task.FromResult(Credentials.SingleOrDefault(x => x.AccountId == (Guid)a[0]!)),
                "SecurityAsync" => Task.FromResult(States.SingleOrDefault(x => x.AccountId == (Guid)a[0]!)),
                "RevokeSessionsAsync" => Revoke(),
                "AddRegistration" => Register((Account)a[0]!, (AccountSecurityState)a[1]!, (PasswordCredential)a[2]!),
                "AddEvent" => Event((OutboxMessage)a[0]!),
                _ => throw new InvalidOperationException("Unexpected account store call " + m.Name)
            });
            var rules = new ScopeRules();
            var delegation = new StaffDelegationValidator(store, new OwnedPermissions("iam.role_assignments.manage"), rules, TimeProvider.System);
            var authorization = InitialPasswordTests.Port.Create<IScopedAuthorizationService>((m, a) =>
                Task.FromResult(new AuthorizationDecision(CanRead && (string)a[2]! == "iam.role_assignments.read", CanRead ? "ALLOWED" : "DENIED")));
            Service = new(store, accounts, delegation, authorization, new TestActor(Actor, Guid.NewGuid()), Mail, new Hasher(),
                new PasswordPolicy(new()), TimeProvider.System);
        }
        private Page<AssignmentView> Page(Scope scope, Guid? accountId)
        {
            var items = Assignments.Where(x => x.AccountId == accountId && x.TargetScopeType == scope.Type && x.TargetScopeId == scope.Id)
                .Select(ScopeRules.View).ToList();
            return new(items, 1, 100, items.Count);
        }
        private object? Add(AccountRoleAssignment assignment) { Assignments.Add(assignment); return null; }
        private object? Register(Account account, AccountSecurityState state, PasswordCredential credential)
        { Accounts.Add(account); States.Add(state); Credentials.Add(credential); return null; }
        private object? Event(OutboxMessage message) { Events.Add(message.EventType); return null; }
        private Task Revoke() { RevokedSessions++; return Task.CompletedTask; }
        public CreateStaffAccountRequest Request(string email = "staff@example.test") => new() { Email = email, DisplayName = "Nguyễn An",
            RoleId = Custom.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = Tenant };
    }

    [Fact]
    public async Task Creates_staff_with_emailed_temporary_password_that_must_be_changed()
    {
        var s = new Scenario();
        var result = await s.Service.CreateAsync(s.Request());
        Assert.True(result.EmailSent);
        var account = Assert.Single(s.Accounts, x => x.AccountId == result.AccountId);
        Assert.Equal((AccountStatus.ACTIVE, s.Actor), (account.Status, account.CreatedByAccountId));
        var credential = Assert.Single(s.Credentials);
        Assert.True(credential.MustChangePassword);
        var (email, role, password) = Assert.Single(s.Mail.Sent);
        Assert.Equal(("staff@example.test", "Nhân sự sự kiện"), (email, role));
        Assert.Equal("hash:" + password, credential.PasswordHash);
        new PasswordPolicy(new()).Validate(password);
        var assignment = Assert.Single(s.Assignments);
        Assert.Equal((s.Custom.RoleId, ScopeType.TENANT, (Guid?)s.Tenant), (assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId));
        Assert.Equal(["StaffAccountCreated", "RoleAssignmentGranted"], s.Events);
    }

    [Fact]
    public async Task Existing_email_and_missing_association_authority_are_refused_without_writes()
    {
        var s = new Scenario();
        Assert.Equal("EMAIL_ALREADY_REGISTERED", (await Assert.ThrowsAsync<IamException>(() => s.Service.CreateAsync(s.Request("admin@example.test")))).Code);
        s.Authority.TargetScopeId = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Assert.ThrowsAsync<IamException>(() => s.Service.CreateAsync(s.Request()))).Code);
        Assert.Empty(s.Credentials); Assert.Empty(s.Assignments); Assert.Empty(s.Mail.Sent); Assert.Empty(s.Events);
    }

    [Fact]
    public async Task Temporary_password_is_reissued_only_until_the_staff_member_sets_their_own()
    {
        var s = new Scenario();
        var created = await s.Service.CreateAsync(s.Request());
        var credential = Assert.Single(s.Credentials); var first = credential.PasswordHash;
        var scope = new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = s.Tenant };
        var again = await s.Service.ReissueTemporaryPasswordAsync(created.AccountId, scope);
        Assert.True(again.EmailSent);
        Assert.NotEqual(first, credential.PasswordHash);
        Assert.Equal("hash:" + s.Mail.Sent[^1].Password, credential.PasswordHash);
        Assert.Equal(2, credential.CredentialVersion); Assert.Equal(1, s.RevokedSessions);
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", (await Assert.ThrowsAsync<IamException>(() => s.Service.ReissueTemporaryPasswordAsync(created.AccountId,
            new() { TargetScopeType = ScopeType.TENANT, TargetScopeId = Guid.NewGuid() }))).Code);
        credential.MustChangePassword = false;
        Assert.Equal("STAFF_ALREADY_ACTIVATED", (await Assert.ThrowsAsync<IamException>(() => s.Service.ReissueTemporaryPasswordAsync(created.AccountId, scope))).Code);
        Assert.Equal(2, s.Mail.Sent.Count);
    }

    [Fact]
    public async Task Detail_shows_own_staff_only_to_readers_of_that_association()
    {
        var s = new Scenario();
        var created = await s.Service.CreateAsync(s.Request());
        var scope = new StaffScopeRequest { TargetScopeType = ScopeType.TENANT, TargetScopeId = s.Tenant };
        var detail = await s.Service.DetailAsync(created.AccountId, scope);
        Assert.Equal(("staff@example.test", "Nguyễn An", "Quản trị", true), (detail.Email, detail.DisplayName, detail.CreatedByName, detail.AwaitingFirstPassword));
        Assert.Equal(s.Custom.RoleId, Assert.Single(detail.Assignments).RoleId);
        Assert.Null(detail.LastSignInAt);
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", (await Assert.ThrowsAsync<IamException>(() => s.Service.DetailAsync(created.AccountId,
            new() { TargetScopeType = ScopeType.TENANT, TargetScopeId = Guid.NewGuid() }))).Code);
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", (await Assert.ThrowsAsync<IamException>(() => s.Service.DetailAsync(s.Actor, scope))).Code);
        s.CanRead = false;
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<IamException>(() => s.Service.DetailAsync(created.AccountId, scope))).Code);
    }

    [Fact]
    public async Task Revoked_staff_can_be_given_a_role_again_but_strangers_and_active_staff_cannot()
    {
        var s = new Scenario();
        var created = await s.Service.CreateAsync(s.Request());
        var request = new ReinstateStaffRequest { RoleId = s.Custom.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = s.Tenant };
        Assert.Equal("ROLE_ALREADY_ASSIGNED", (await Assert.ThrowsAsync<IamException>(() => s.Service.ReinstateAsync(created.AccountId, request))).Code);
        Assert.Single(s.Assignments).Status = RoleAssignmentStatus.REVOKED;
        var again = await s.Service.ReinstateAsync(created.AccountId, request);
        Assert.Equal(("ACTIVE", "Nhân sự sự kiện", "Nguyễn An"), (again.Status, again.RoleName, again.AccountName));
        Assert.Equal(2, s.Assignments.Count);
        Assert.Equal("RoleAssignmentGranted", s.Events[^1]);
        // The administrator is not Staff of this tenant in the store: an unrelated account is never pulled in.
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", (await Assert.ThrowsAsync<IamException>(() => s.Service.ReinstateAsync(s.Actor, request))).Code);
    }

    [Theory]
    [InlineData("Nhân sự sự kiện", "NHAN_SU_SU_KIEN")]
    [InlineData("  Điều phối -- Đối ngoại 2  ", "DIEU_PHOI_DOI_NGOAI_2")]
    [InlineData("!!!", "VAI_TRO")]
    [InlineData("Association admin", "VAI_TRO_ASSOCIATION_ADMIN")]
    public void Role_code_is_derived_from_the_vietnamese_name(string name, string code)
        => Assert.Equal(code, ScopeRules.RoleCodeFromName(name));
}
