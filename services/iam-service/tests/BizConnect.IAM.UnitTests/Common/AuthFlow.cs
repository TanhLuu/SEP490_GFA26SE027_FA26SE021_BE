using System.Net;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Commands.Login;
using BizConnect.IAM.Application.Features.Authentication.Commands.RefreshSession;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>Sign-in and token refresh against the harness, used by the session and MFA cases.</summary>
public static class AuthFlow
{
    public static LoginRequest Credentials(string email = "owner@bizconnect.test", string password = "Password1!", LoginDevice? device = null) =>
        new() { Email = email, Password = password, Device = device };

    public static Task<LoginResult> Login(this IamHarness h, LoginRequest request) =>
        new LoginCommandHandler(h.Accounts, h.Auth, h.Hasher, h.Dummy, h.Tokens, h.Issuer(), h.SessionActions(),
            new LoginSecurityPolicy(new LoginSecurityOptions()), h.Sessions, h.Requirement, h.Challenges, h.Totp, h.PasswordOptions, h.Clock, h.Requirement)
            .Handle(new(request, IPAddress.Loopback), default);

    public static Task<TokenPair> Refresh(this IamHarness h, string refreshToken) =>
        new RefreshSessionCommandHandler(h.Accounts, h.Auth, h.Tokens, h.Issuer(), h.SessionActions(), h.Sessions, h.Clock)
            .Handle(new(new RefreshRequest { RefreshToken = refreshToken }), default);
}
