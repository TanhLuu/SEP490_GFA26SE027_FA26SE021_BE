using System.Security.Claims;
using BizConnect.Auth;
using BizConnect.Http;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using BizConnect.CommunityEvent.Infrastructure.External;

namespace BizConnect.CommunityEvent.API.Security;
public static class AuthenticationExtensions
{
    public static IServiceCollection AddIamAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection(JwtOptions.SectionName);
        var jwt = section.Get<JwtOptions>() ?? throw new InvalidOperationException("IAM JWT trust is required.");
        if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience) || string.IsNullOrWhiteSpace(jwt.KeyId) || !TrustedEndpoint.TryResolve(jwt.IamBaseUrl, null, TrustedEndpointOptions.HttpsOnlyWithoutAuthority, out _))
            throw new InvalidOperationException("IAM RSA trust and HTTPS base URL must be configured.");
        using var rsa = RSA.Create();
        try
        {
            if (!jwt.PublicKeyPem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
                throw new CryptographicException();
            rsa.ImportFromPem(jwt.PublicKeyPem);
            if (rsa.KeySize < 2048)
                throw new CryptographicException();
        }
        catch (Exception error)when (error is ArgumentException or CryptographicException)
        {
            throw new InvalidOperationException("IAM public RSA key is missing or invalid.");
        }

        var key = new RsaSecurityKey(rsa.ExportParameters(false))
        {
            KeyId = jwt.KeyId
        };
        services.Configure<JwtOptions>(section);
        services.AddHttpContextAccessor();
        services.AddHttpClient<IamUserClient>(http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new()
            {
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                TryAllIssuerSigningKeys = false,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidTypes = ["JWT"],
                ValidateIssuer = true,
                ValidIssuer = jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                RoleClaimType = jwt.RoleClaim,
                NameClaimType = "sub",
                IncludeTokenOnFailedValidation = false
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    if (context.SecurityToken is not JsonWebToken token || IamUserTokenValidator.ValidateClaims(token, jwt.KeyId, TokenContract) is null)
                    {
                        context.Fail("Invalid IAM token contract.");
                        return;
                    }

                    // Discard all caller-supplied authority, including locally named projected claims.
                    context.Principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", token.Subject)], JwtBearerDefaults.AuthenticationScheme, "sub", jwt.RoleClaim));
                    var client = context.HttpContext.RequestServices.GetRequiredService<IamUserClient>();
                    if (!await client.ProjectAsync(context.Principal, context.HttpContext.RequestAborted))
                        context.Fail("IAM session or scope is invalid.");
                }
            };
        });
        return services;
    }

    private static readonly IamUserTokenValidationOptions TokenContract = new()
    {
        Section = JwtOptions.SectionName,
        MaximumLifetime = TimeSpan.FromHours(1)
    };
}
