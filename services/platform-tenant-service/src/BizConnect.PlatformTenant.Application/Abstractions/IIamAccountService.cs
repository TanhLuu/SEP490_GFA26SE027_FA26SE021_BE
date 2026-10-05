namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record IamAccountStatusResult(
    Guid AccountId,
    bool VerificationAvailable,
    bool Exists,
    bool IsActive,
    bool IsVerified,
    bool IsUsable);

public interface IIamAccountService
{
    Task<IamAccountStatusResult> GetAccountStatusAsync(
        Guid accountId,
        CancellationToken cancellationToken);
}
