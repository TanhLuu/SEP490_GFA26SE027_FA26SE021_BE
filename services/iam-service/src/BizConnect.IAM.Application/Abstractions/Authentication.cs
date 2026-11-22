using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Application.Features.Authentication;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Identity resolved from a cryptographically validated token and live session, never client-supplied actor IDs.</summary>
public interface ICurrentAccount
{
    bool IsAuthenticated { get; }
    Guid AccountId { get; }
    Guid SessionId { get; }
}
/// <summary>Signs the short-lived proof that the session owner just re-entered their password (and MFA code) for one purpose.</summary>
public interface IStepUpTokenService
{
    Features.Mfa.StepUpResult Issue(Guid accountId, Guid sessionId, string purpose, bool mfa, DateTimeOffset now);
}
/// <summary>Issues short-lived signed JWTs for an already authorized session; JWT strings are not persisted.</summary>
public interface IAccessTokenService
{
    AccessTokenResult Issue(Guid accountId, Guid sessionId, Guid stamp, DateTimeOffset now, string? secondFactor = null);
}
/// <summary>Performs comparable adaptive-hash work for unknown accounts to reduce timing-based enumeration.</summary>
public interface IDummyPasswordVerifier { void Verify(string password); }
/// <summary>Checks live status, revocation, expiry and security stamp on every authenticated request.</summary>
public interface ISessionAccessValidator
{
    Task<bool> ValidateAsync(Guid accountId, Guid sessionId, Guid stamp, CancellationToken ct, bool mfa = false);
}
/// <summary>Account-locked authentication persistence. Conditional consume must affect exactly one unused token.</summary>
public interface IAuthenticationStore
{
    Task<Device?> DeviceAsync(Guid accountId, byte[] hash, CancellationToken ct);
    Task<Device?> DeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct);
    Task<Session?> SessionAsync(Guid accountId, Guid sessionId, CancellationToken ct);
    Task<Guid?> RefreshOwnerAsync(byte[] hash, CancellationToken ct);
    Task<RefreshToken?> RefreshAsync(byte[] hash, CancellationToken ct);
    Task<bool> ConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct);
    Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct, int page = 1, int pageSize = 20);
    Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct, int page = 1, int pageSize = 20);
    void Add(Device device);
    void Add(Session session);
    void Add(RefreshToken token);
}
