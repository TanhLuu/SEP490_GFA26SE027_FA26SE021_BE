using System.Security.Cryptography;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
namespace BizConnect.B2BNetworking.Infrastructure.Integration;

public sealed class BusinessCardShareTokens(IDataProtectionProvider provider) : IBusinessCardShareTokens
{
    private readonly IDataProtector protector = provider.CreateProtector("BizConnect.BusinessCard.Share.v1");
    public string Protect(BusinessCard card) => "bc1." + protector.Protect($"{card.BusinessCardId:D}:{Convert.ToBase64String(card.QrTokenHash)}");
    public BusinessCardShare? Read(string token)
    {
        if (token.Length > 2048 || !token.StartsWith("bc1.", StringComparison.Ordinal)) return null;
        try
        {
            var parts = protector.Unprotect(token[4..]).Split(':');
            if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "D", out var id)) return null;
            var hash = Convert.FromBase64String(parts[1]);
            return hash.Length == 32 ? new(id, hash) : null;
        }
        catch (Exception e) when (e is CryptographicException or FormatException or ArgumentException) { return null; }
    }
}

// Read the current user's IAM profile with their validated bearer, only at the configured IAM
// authority. No caller-supplied account, name, company or URL is trusted as profile information.
public sealed class BusinessCardOwnerProfile(PrivateAuthorityClient client, IHttpContextAccessor context, HttpClient http) : IBusinessCardOwnerProfile
{
    private sealed record Profile(Guid AccountId, string DisplayName, string Status);
    public async Task<string> NameAsync(Guid accountId, CancellationToken ct)
    {
        var (endpoint, _) = client.GetGrpcContext("iam-service");
        if (!AuthenticationHeaderValue.TryParse(context.HttpContext?.Request.Headers.Authorization, out var authorization) ||
            !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(authorization.Parameter)) throw new RequestFailure(401, "UNAUTHENTICATED");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, "api/accounts/me"));
        request.Headers.Authorization = authorization;
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE");
            var profile = await response.Content.ReadFromJsonAsync<Profile>(cancellationToken: ct);
            if (profile is null || profile.AccountId != accountId || profile.Status != "ACTIVE" || string.IsNullOrWhiteSpace(profile.DisplayName))
                throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE");
            return profile.DisplayName;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE"); }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException or NotSupportedException) { throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE"); }
    }
}
