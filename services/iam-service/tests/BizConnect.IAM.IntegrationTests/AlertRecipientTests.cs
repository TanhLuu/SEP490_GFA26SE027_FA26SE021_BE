using BizConnect.IAM.Infrastructure.Persistence.Seeding;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

// Feature 4 "Member non-renewal classifier" of the Test Report.
public sealed class AlertRecipientTests(IamDatabase fixture) : IClassFixture<IamDatabase>
{
    [Fact(DisplayName = "IT-IAM-005: Non-renewal alerts reach the association admin and staff whose custom role grants INSIGHTS_REPORT_READ, nobody else")]
    public async Task IT_IAM_005_RecipientsAreAdminsAndReportReaders()
    {
        await using var db = fixture.Open();
        await new AuthorizationSeeder(db, TimeProvider.System).SeedAsync();
        var now = DateTimeOffset.UtcNow;
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var reportRead = await db.Permissions.SingleAsync(p => p.Code == "INSIGHTS_REPORT_READ");
        var contentRead = await db.Permissions.SingleAsync(p => p.Code == "COMMUNITY_CONTENT_READ");
        var admin = await db.Roles.SingleAsync(r => r.Code == "ASSOCIATION_ADMIN");

        Account Person(AccountStatus status = AccountStatus.ACTIVE)
        {
            var account = new Account { AccountId = Guid.NewGuid(), Email = Guid.NewGuid().ToString("N") + "@example.test", DisplayName = "Fixture",
                Status = status, CreationSource = AccountCreationSource.SELF_REGISTRATION, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
            db.Accounts.Add(account);
            return account;
        }
        Role Custom(Guid owner, Permission permission, RoleStatus status = RoleStatus.ACTIVE)
        {
            var role = new Role { RoleId = Guid.NewGuid(), Code = "R" + Guid.NewGuid().ToString("N")[..8], Name = "Staff", RoleType = RoleType.CUSTOM,
                OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = owner, Status = status, CreatedAt = now, UpdatedAt = now };
            db.Roles.Add(role);
            db.RolePermissions.Add(new() { RoleId = role.RoleId, PermissionId = permission.PermissionId, GrantedAt = now });
            return role;
        }
        void Assign(Account account, Role role, Guid scope, DateTimeOffset? revokedAt = null) => db.AccountRoleAssignments.Add(new()
        {
            AssignmentId = Guid.NewGuid(), AccountId = account.AccountId, RoleId = role.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = scope,
            Status = revokedAt is null ? RoleAssignmentStatus.ACTIVE : RoleAssignmentStatus.REVOKED, GrantSourceType = RoleGrantSourceType.MANUAL,
            EffectiveFrom = now.AddDays(-1), RevokedAt = revokedAt, CreatedAt = now
        });

        var associationAdmin = Person(); Assign(associationAdmin, admin, tenant);
        var reporter = Person(); Assign(reporter, Custom(tenant, reportRead), tenant);
        var editor = Person(); Assign(editor, Custom(tenant, contentRead), tenant);                     // other permission
        var revoked = Person(); Assign(revoked, Custom(tenant, reportRead), tenant, now.AddHours(-1));  // assignment revoked
        var inactiveRole = Person(); Assign(inactiveRole, Custom(tenant, reportRead, RoleStatus.INACTIVE), tenant);
        var suspended = Person(AccountStatus.SUSPENDED); Assign(suspended, Custom(tenant, reportRead), tenant);
        var elsewhere = Person(); Assign(elsewhere, Custom(other, reportRead), other);                  // other association
        await db.SaveChangesAsync();

        var recipients = await new EngagementSignalReader(db, TimeProvider.System).ReadAsync(tenant, default);

        Assert.Equal(new[] { associationAdmin.AccountId, reporter.AccountId }.Order(), recipients.AccountIds);
    }
}
