using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

public sealed partial class AdministrationWorkflowTests
{

[Fact]
[Trait("Suite", "Infrastructure")]
public async Task Concurrent_admin_disables_and_trusted_revoke_cannot_remove_final_usable_super_admin()
{
    var first = await UserWithRole();
    var second = await UserWithRole();
    async Task<string> Attempt(User actor, User target)
    {
        try
        {
            await State(actor, target.Account, "suspend");
            return "ok";
        }
        catch (IamException e)
        {
            return e.Code;
        }
    }

    var results = await Task.WhenAll(Attempt(first, second), Attempt(second, first));
    Assert.Single(results, x => x == "ok");
    await using var db = fixture.CreateContext();
    var remaining = Assert.Single(await db.Accounts.Where(a => a.Status == AccountStatus.ACTIVE).ToListAsync());
    var assignment = await db.AccountRoleAssignments.SingleAsync(a => a.AccountId == remaining.AccountId);
    await Reject(() => Service(async sp =>
    {
        await sp.GetRequiredService<ISystemRoleAssignmentService>().RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Revoke");
        return true;
    }), "LAST_SUPER_ADMIN_PROTECTED");
}

}
