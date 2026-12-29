using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.IntegrationTests.Fixtures;

/// <summary>Replaces only the e-mail delivery: keeps the last code and temporary password that would have been sent.</summary>
public sealed class TestMessages : IAccountActionMessageSender, IStaffWelcomeMessageSender
{
    public Dictionary<(string Email, AccountActionTokenPurpose Purpose), string> Codes { get; } = [];
    public Dictionary<string, string> TemporaryPasswords { get; } = [];

    public Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose,
        string rawToken, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        Codes[(email, purpose)] = rawToken;
        return Task.CompletedTask;
    }

    public Task<bool> SendStaffWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string roleName,
        string creatorDisplayName, string temporaryPassword, CancellationToken ct)
    {
        TemporaryPasswords[email] = temporaryPassword;
        return Task.FromResult(true);
    }
}
