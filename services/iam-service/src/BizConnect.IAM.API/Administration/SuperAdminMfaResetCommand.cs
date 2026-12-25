using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration.Commands.ResetSuperAdminMfa;
using MediatR;

namespace BizConnect.IAM.API.Administration;

/// <summary>Explicit operator action on the server for a Super Admin who lost the authenticator app and recovery codes.</summary>
public static class SuperAdminMfaResetCommand
{
    public const string Name = "--reset-super-admin-mfa";

    public static async Task<int> RunAsync(IServiceProvider services, string email, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ResetSuperAdminMfaCommand(email), ct);
            Console.WriteLine("MFA removed and every session ended. Sign in with the current password and enroll a new authenticator app now.");
            return 0;
        }
        catch (IamException ex)
        {
            Console.Error.WriteLine($"MFA reset refused: {ex.Code}. Nothing was changed.");
            return 1;
        }
        catch (Exception)
        {
            // Database exceptions can include connection strings.
            Console.Error.WriteLine("MFA reset failed. Verify the database connection and schema. Nothing was changed.");
            return 1;
        }
    }
}
