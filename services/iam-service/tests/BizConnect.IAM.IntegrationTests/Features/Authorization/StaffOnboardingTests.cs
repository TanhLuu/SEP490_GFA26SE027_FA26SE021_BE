using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authorization;

[Trait("Flow", "MF01")]
public sealed class StaffOnboardingTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task AssociationAdmin_CreatesARoleAndAStaffAccount_WhoMustReplaceTheTemporaryPassword()
    {
        var tenant = Guid.NewGuid();
        var admin = await SeedAccountAsync();
        var adminRole = await AssignAsync(admin, tenant, custom: false, support: true);
        await GrantAsync(adminRole, "iam.roles.manage", "iam.role_permissions.manage", "iam.role_assignments.manage");
        var session = (await EnrollAsync(admin)).Enrollment.Tokens;

        using var created = await SendAsync(session, HttpMethod.Post, "/api/roles", new CreateRoleRequest
        { Name = "Nhân sự hỗ trợ", OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant, PermissionCodes = ["TENANT_SUPPORT_READ"] });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        using var role = JsonDocument.Parse(await created.Content.ReadAsStringAsync());

        const string email = "staff@integration.test";
        using var staff = await SendAsync(session, HttpMethod.Post, "/api/staff-accounts", new CreateStaffAccountRequest
        { Email = email, DisplayName = "Lê Nhân Sự", RoleId = role.RootElement.GetProperty("roleId").GetGuid(), TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant });
        Assert.True(staff.StatusCode == HttpStatusCode.Created, await staff.Content.ReadAsStringAsync());

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var account = await db.Accounts.AsNoTracking().SingleAsync(x => x.Email == email);
        Assert.True((await db.PasswordCredentials.AsNoTracking().SingleAsync(x => x.AccountId == account.AccountId)).MustChangePassword);
        Assert.Equal((RoleAssignmentStatus.ACTIVE, (Guid?)tenant), await db.AccountRoleAssignments.AsNoTracking()
            .Where(x => x.AccountId == account.AccountId).Select(x => new ValueTuple<RoleAssignmentStatus, Guid?>(x.Status, x.TargetScopeId)).SingleAsync());
        await ChallengeAsync(account, "PASSWORD_CHANGE_REQUIRED", Factory.Messages.TemporaryPasswords[email]);
    }

    private async Task GrantAsync(Role role, params string[] codes)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        var now = Factory.Clock.GetUtcNow();
        foreach (var code in codes)
        {
            var permission = new Permission { PermissionId = Guid.NewGuid(), Code = code, Name = code, ServiceName = "iam-service",
                Status = PermissionStatus.ACTIVE, CreatedAt = now };
            db.Permissions.Add(permission);
            db.RolePermissions.Add(new RolePermission { RoleId = role.RoleId, PermissionId = permission.PermissionId, GrantedAt = now });
        }
        await db.SaveChangesAsync();
        foreach (var id in await db.Permissions.Select(x => x.PermissionId).ToListAsync())
            db.PermissionScopes.Add(new PermissionScope { PermissionId = id, ScopeType = ScopeType.TENANT });
        await db.SaveChangesAsync();
    }
}
