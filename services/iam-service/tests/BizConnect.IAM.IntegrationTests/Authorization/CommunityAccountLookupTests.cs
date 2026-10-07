using System.Net;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Features.Community.Queries;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.IntegrationTests.Accounts;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.IAM.IntegrationTests.Authorization;
public sealed partial class AuthorizationWorkflowTests
{
    [Fact]
    public async Task CommunityAccountLookup_BindsPrivateTenantAndUsesActiveScopedAssignments()
    {
        var admin=await Admin();var owner=await Admin("BUSINESS_OWNER");var unknown=Guid.NewGuid();
        using var signer=new BizConnect.IAM.IntegrationTests.CommunityTestSigner();
        await using var host=new AccountApiFactory(fixture,settings:signer.Settings);
        using var c=host.CreateClient();var tenant=admin.Scope.Id!.Value;var route=$"/api/internal/community/tenants/{tenant}";
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync(route+$"/accounts/{admin.Account.AccountId}")).StatusCode);
        c.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(Guid.NewGuid(),"iam-service"));
        c.DefaultRequestHeaders.Add("X-Tenant-Id",tenant.ToString());Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync(route+$"/accounts/{admin.Account.AccountId}")).StatusCode);
        c.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(tenant,"iam-service"));
        var r=await c.PostAsJsonAsync(route+"/account-targets/validate",new[]{admin.Account.AccountId,owner.Account.AccountId,unknown});Assert.Equal(HttpStatusCode.OK,r.StatusCode);
        var data=(await r.Content.ReadFromJsonAsync<AccountTargetBatch>())!;
        Assert.True(data.Accounts[0].IsUsable);Assert.True(data.Accounts[0].TenantScoped);Assert.Null(data.Accounts[0].CompanyId);
        Assert.False(data.Accounts[1].TenantScoped);Assert.Equal(owner.Scope.Id,data.Accounts[1].CompanyId);Assert.False(data.Accounts[2].IsUsable);
        await using var db=fixture.CreateContext();var grant=await db.AccountRoleAssignments.SingleAsync(x=>x.AccountId==admin.Account.AccountId);
        grant.RevokedAt=api.Clock.GetUtcNow();grant.Status=RoleAssignmentStatus.REVOKED;await db.SaveChangesAsync();
        var after=(await c.GetFromJsonAsync<AccountTargetContext>(route+$"/accounts/{admin.Account.AccountId}"))!;Assert.False(after.TenantScoped);
    }
}
