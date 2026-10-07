using System.Collections.Concurrent;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.IntegrationTests.Accounts;

public sealed class InvitationMessage
{
    public required string Email { get; init; }
    public required string Token { get; init; }
    public required string RoleName { get; init; }
    public ScopeType ScopeType { get; init; }
    public Guid ScopeId { get; init; }
}
public sealed class CapturingInvitationSender : IAccessInvitationMessageSender
{
    public ConcurrentQueue<InvitationMessage> Messages { get; } = new();
    public bool Fail { get; set; }
    public Func<Task>? BeforeSend { get; set; }
    public async Task SendInvitationAsync(Guid invitationId, string email, string inviter, string roleName, ScopeType type, Guid id, string token, DateTimeOffset expires, CancellationToken ct)
    {
        if (BeforeSend is not null) await BeforeSend();
        Messages.Enqueue(new() { Email = email, Token = token, RoleName = roleName, ScopeType = type, ScopeId = id });
        if (Fail) throw new InvalidOperationException("Provider failure with secret " + token);
    }
    public string LastToken(string email) => Messages.Last(m => m.Email == email).Token;
}
