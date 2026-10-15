using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.IntegrationTests.Accounts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

public sealed partial class AdministrationWorkflowTests
{
    [Fact]
    [Trait("Suite", "API")]
    public async Task Normal_startup_ignores_legacy_admin_seed_and_bootstrap_flags()
    {
        using var host = api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DevelopmentSuperAdmin:Enabled", "true");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<BootstrapSuperAdminOptions>();
                services.AddSingleton(BootstrapInputs());
            });
        });
        using var client = host.CreateClient();
        await using var db = fixture.CreateContext();
        Assert.Empty(await db.Accounts.ToListAsync());
        Assert.Empty(await db.PasswordCredentials.ToListAsync());
        Assert.Empty(await db.AccountRoleAssignments.ToListAsync());
    }
}
