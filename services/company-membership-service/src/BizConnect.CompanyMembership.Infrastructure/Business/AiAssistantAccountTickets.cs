using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed record AiAssistantAccountGrant(Guid CompanyId, string Ticket)
{ public override string ToString() => "AiAssistantAccountGrant [REDACTED]"; }
public sealed record AiAssistantAccountTicketScope(Guid TenantId, Guid ActorId, Guid CompanyId);

/// <summary>Two-minute capability for exactly one owner/company/tenant, issued after owner authorization.</summary>
public sealed class AiAssistantAccountTickets(IConfiguration config, TimeProvider clock)
{
    private const string Audience = "company-assistant-account-read";
    private const string Type = "bizconnect-account-read+jwt";
    private RsaSecurityKey Key(RSA rsa)
    {
        rsa.ImportFromPem(config["AiServiceAuthentication:PrivateKeyPem"] ?? "");
        if (rsa.KeySize < 2048) throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
        return new(rsa) { KeyId = config["AiServiceAuthentication:KeyId"], CryptoProviderFactory = new() { CacheSignatureProviders = false } };
    }
    public AiAssistantAccountGrant Create(Guid tenant, Guid actor, Guid company)
    {
        if (tenant == Guid.Empty || actor == Guid.Empty || company == Guid.Empty) throw new BusinessException(403, "AI_ACCOUNT_SCOPE_INVALID");
        using var rsa = RSA.Create(); var key = Key(rsa); var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var ticket = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
            Issuer = config["AiServiceAuthentication:Issuer"], Audience = Audience, TokenType = Type,
            Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["scope"] = "assistant.account.read",
                ["tenant_id"] = tenant.ToString("D"), ["actor_id"] = actor.ToString("D"), ["company_id"] = company.ToString("D"),
                ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120 },
            SigningCredentials = new(key, SecurityAlgorithms.RsaSha256)
        });
        return new(company, ticket);
    }
    public async Task<AiAssistantAccountTicketScope> VerifyAsync(string? value)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 8192) throw new BusinessException(401, "AI_ACCOUNT_TICKET_INVALID");
            using var rsa = RSA.Create(); var key = Key(rsa); var now = clock.GetUtcNow().UtcDateTime;
            var result = await new JsonWebTokenHandler().ValidateTokenAsync(value, new TokenValidationParameters {
                ValidateIssuerSigningKey = true, IssuerSigningKey = key, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidTypes = [Type], ValidateIssuer = true, ValidIssuer = config["AiServiceAuthentication:Issuer"],
                ValidateAudience = true, ValidAudience = Audience, ValidateLifetime = true, RequireExpirationTime = true,
                IncludeTokenOnFailedValidation = false, TryAllIssuerSigningKeys = false,
                LifetimeValidator = (begins, expires, _, _) => begins.HasValue && expires.HasValue
                    && begins.Value <= now.AddSeconds(5) && expires.Value > now && expires.Value > begins.Value
                    && expires.Value - begins.Value <= TimeSpan.FromSeconds(120)
            });
            if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != key.KeyId
                || token.Subject != "company-membership-service" || !token.TryGetPayloadValue<string>("scope", out var scope)
                || scope != "assistant.account.read") throw new BusinessException(401, "AI_ACCOUNT_TICKET_INVALID");
            Guid Id(string name) => token.TryGetPayloadValue<string>(name, out var raw) && Guid.TryParse(raw, out var id)
                && id != Guid.Empty ? id : throw new BusinessException(401, "AI_ACCOUNT_TICKET_INVALID");
            return new(Id("tenant_id"), Id("actor_id"), Id("company_id"));
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException or SecurityTokenException)
        { throw new BusinessException(401, "AI_ACCOUNT_TICKET_INVALID"); }
    }
}
