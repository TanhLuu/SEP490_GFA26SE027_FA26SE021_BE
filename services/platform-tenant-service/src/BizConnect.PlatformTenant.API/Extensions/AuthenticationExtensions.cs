using BizConnect.PlatformTenant.Application.Common;
using BizConnect.Auth;
using BizConnect.Http;

using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.PlatformTenant.API.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.API.Extensions;
public static class AuthenticationExtensions
{
    public static IServiceCollection AddPlatformTenantAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection(JwtOptions.SectionName);
        var jwt = section.Get<JwtOptions>() ?? throw new InvalidOperationException("IAM JWT trust is required.");
        var trustUrlValid = TrustedEndpoint.TryResolve(jwt.IamBaseUrl, null, TrustedEndpointOptions.HttpsOnlyWithoutAuthority, out var endpoint);
        if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience) || string.IsNullOrWhiteSpace(jwt.KeyId) || !trustUrlValid)
            throw new InvalidOperationException("IAM RSA trust and HTTPS base URL must be configured.");
        RsaSecurityKey? key = null;
        if (!jwt.UseJwks)
        {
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

            key = new RsaSecurityKey(rsa.ExportParameters(false))
            {
                KeyId = jwt.KeyId
            };
        }

        services.Configure<JwtOptions>(section);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentAccount, HttpContextCurrentAccount>();
        services.AddHttpClient<IamUserClient>(http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        if (jwt.UseJwks)
        {
            services.AddHttpClient(IamJwksRetriever.HttpClientName, http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(3) });
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IHttpClientFactory>((options, factory) =>
            {
                var http = factory.CreateClient(IamJwksRetriever.HttpClientName);
                options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(new Uri(endpoint, ".well-known/jwks.json").AbsoluteUri, new IamJwksRetriever(http, jwt), new HttpDocumentRetriever(http) { RequireHttps = true })
                {
                    AutomaticRefreshInterval = TimeSpan.FromMinutes(5),
                    RefreshInterval = TimeSpan.FromSeconds(30),
                    UseLastKnownGoodConfiguration = false
                };
            });
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.SaveToken = false;
            options.IncludeErrorDetails = false;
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
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.Authenticated, policy => policy.RequireAuthenticatedUser());
            options.AddPolicy(AuthorizationPolicies.SuperAdminOnly, policy => policy.RequireAuthenticatedUser().RequireRole(jwt.SuperAdminRole));
            options.AddPolicy(AuthorizationPolicies.TenantScopedOperator, policy => policy.RequireAuthenticatedUser());
        });
        return services;
    }

    private static readonly IamUserTokenValidationOptions TokenContract = new()
    {
        Section = JwtOptions.SectionName,
        MaximumLifetime = TimeSpan.FromHours(1)
    };
}
