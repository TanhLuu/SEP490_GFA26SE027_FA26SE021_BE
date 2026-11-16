using BizConnect.IAM.Infrastructure.Persistence.Seeding;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.BootstrapSuperAdmin;
using MediatR;

namespace BizConnect.IAM.API.Administration;

/// <summary>Explicit operator action after database initialization; no listeners, background workers or demo seeders.</summary>
public static class SuperAdminBootstrapCommand
{
    public static async Task<int> RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<BootstrapSuperAdminOptions>();
        try
        {
            if (!options.Enabled)
            {
                Console.Error.WriteLine("Bootstrap disabled. Enable BootstrapSuperAdmin only for the operator provisioning command.");
                return 2;
            }
            await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync(ct);
            var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new BootstrapSuperAdminCommand(), ct);
            Console.WriteLine(result == BootstrapSuperAdminResult.Created
                ? "SUPER_ADMIN created. Change the initial password at login and complete MFA. Remove bootstrap secrets and disable bootstrap now."
                : "SUPER_ADMIN already exists. No account, password or role was changed.");
            return 0;
        }
        catch (Exception)
        {
            // Provider/database exceptions can include connection strings or configured values.
            Console.Error.WriteLine("Bootstrap refused or failed. Verify the existing administrator, database/schema, secret inputs and password policy. No credential values are logged.");
            return 1;
        }
        finally { options.InitialPassword = string.Empty; }
    }
}
