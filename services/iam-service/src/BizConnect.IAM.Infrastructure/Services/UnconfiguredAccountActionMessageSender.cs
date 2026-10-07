using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Services;

// Intentionally does not deliver or retain secrets. Replace with a Notification Service adapter.
public sealed class UnconfiguredAccountActionMessageSender(ILogger<UnconfiguredAccountActionMessageSender> logger)
    : IAccountActionMessageSender
{
    public Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose,
        string rawToken, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        logger.LogWarning("Account action delivery is not configured; connect the Notification Service adapter.");
        return Task.CompletedTask;
    }
}

