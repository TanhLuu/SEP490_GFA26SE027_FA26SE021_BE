using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;

/// <summary>Atomically consumes the parent refresh token and issues one child; detected reuse revokes the session and descendants.</summary>
public sealed class RefreshSessionCommandHandler(IAccountLifecycleStore accounts, IAuthenticationStore store, ISecureTokenService tokens,
    SessionTokenIssuer issuer, SessionActions sessionActions, SessionOptions sessions, TimeProvider clock)
    : IRequestHandler<RefreshSessionCommand, TokenPair>
{
    private sealed record Outcome(TokenPair? Pair, IamException? Error);

    public async Task<TokenPair> Handle(RefreshSessionCommand command, CancellationToken ct)
    {
        var raw = command.Request.RefreshToken;
        try { AccountValidation.Token(raw); } catch (IamException) { throw SessionActions.InvalidRefresh(); }
        var hash = tokens.Hash(raw);
        var owner = await store.RefreshOwnerAsync(hash, ct);
        if (owner is null) throw SessionActions.InvalidRefresh();
        var outcome = await accounts.TransactionAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(owner.Value, cancel);
            // Re-read token/session AFTER the common account lock. Never use a stale tracked lookup.
            var token = await store.RefreshAsync(hash, cancel);
            if (account is null || token is null) return new Outcome(null, SessionActions.InvalidRefresh());
            var session = await store.SessionAsync(owner.Value, token.SessionId, cancel);
            var now = clock.GetUtcNow();
            if (session is null) return new Outcome(null, SessionActions.InvalidRefresh());
            if (token.ConsumedAt is not null)
            {
                // Strict reuse policy includes accidental concurrent client refreshes: do not resurrect or return the old child.
                // The denial is returned after committing revocation and reuse evidence, not thrown inside the transaction.
                if (token.ReuseDetectedAt is null)
                {
                    token.ReuseDetectedAt = now;
                    sessionActions.Event("RefreshTokenReuseDetected", owner.Value, session.SessionId, session.DeviceId, "REFRESH_TOKEN_REUSE", now);
                }
                await store.RevokeAsync(owner.Value, session.SessionId, null, now, cancel);
                return new Outcome(null, SessionActions.InvalidRefresh());
            }
            var credential = await accounts.CredentialAsync(owner.Value, cancel);
            var state = await accounts.SecurityAsync(owner.Value, cancel);
            var device = session.DeviceId is { } id ? await store.DeviceAsync(owner.Value, id, cancel) : null;
            if (credential is null || credential.MustChangePassword || state is null || account.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null ||
                token.RevokedAt is not null || token.ExpiresAt <= now || session.RevokedAt is not null ||
                session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now ||
                (session.DeviceId is not null && (device is null || device.RevokedAt is not null)))
                return new Outcome(null, SessionActions.InvalidRefresh());
            if (!await store.ConsumeAsync(token.RefreshTokenId, now, cancel)) return new Outcome(null, SessionActions.InvalidRefresh());
            if (now - session.LastSeenAt >= sessions.ActivityUpdateInterval)
            {
                session.LastSeenAt = now;
                if (device is not null && device.LastSeenAt < now) device.LastSeenAt = now;
                session.IdleExpiresAt = SessionActions.Min(now + sessions.IdleTimeout, session.AbsoluteExpiresAt);
            }
            return new Outcome(issuer.Issue(session, state, token.RefreshTokenId, now), null);
        }, ct);
        return outcome.Pair ?? throw outcome.Error!;
    }
}
