using BizConnect.PlatformTenant.Application.Abstractions;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class FakeIamAccountService : IIamAccountService
{
    public Func<Guid, IamAccountStatusResult> Resolve { get; set; } = accountId =>
        new(accountId, VerificationAvailable: true, Exists: true,
            IsActive: true, IsVerified: true, IsUsable: true);

    public Task<IamAccountStatusResult> GetAccountStatusAsync(
        Guid accountId,
        CancellationToken cancellationToken) => Task.FromResult(Resolve(accountId));
}
