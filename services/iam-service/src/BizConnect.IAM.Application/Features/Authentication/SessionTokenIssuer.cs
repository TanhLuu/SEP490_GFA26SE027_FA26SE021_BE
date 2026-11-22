using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Application.Features.Authentication;

// Used inside an account-locked transaction, only after the required factors succeed.
public sealed class SessionTokenIssuer(IAuthenticationStore store, ISecureTokenService tokens,
    IAccessTokenService access, RefreshTokenOptions options)
{
    public TokenPair Issue(Session session, AccountSecurityState state, Guid? parent, DateTimeOffset now, string? method = null)
    {
        var raw = tokens.Generate();
        var expires = now + options.Lifetime < session.AbsoluteExpiresAt ? now + options.Lifetime : session.AbsoluteExpiresAt;
        store.Add(new RefreshToken { RefreshTokenId = Guid.NewGuid(), SessionId = session.SessionId,
            ParentTokenId = parent, TokenHash = raw.Hash, IssuedAt = now, ExpiresAt = expires });
        // Refresh cannot infer whether the original second factor was OTP or recovery
        // from this schema; represent verified MFA generically rather than invent provenance.
        var jwt = access.Issue(session.AccountId, session.SessionId, state.SecurityStamp, now,
            method ?? (session.MfaVerifiedAt is null ? null : "mfa"));
        return new TokenPair { AccessToken = jwt.Token, AccessTokenExpiresAt = jwt.ExpiresAt,
            RefreshToken = raw.RawToken, RefreshTokenExpiresAt = expires, SessionId = session.SessionId };
    }
}
