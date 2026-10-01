using BizConnect.PlatformTenant.Application.Abstractions;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class DeferredIamAccountService : IIamAccountService
{
    public Task<IamAccountStatusResult> GetAccountStatusAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        Task.FromResult(new IamAccountStatusResult(
            accountId,
            VerificationAvailable: false,
            Exists: false,
            IsActive: false,
            IsVerified: false,
            IsUsable: false));
}
