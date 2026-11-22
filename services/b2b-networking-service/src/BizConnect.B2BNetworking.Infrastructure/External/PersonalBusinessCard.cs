using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Security.Cryptography;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.AspNetCore.Http;

namespace BizConnect.B2BNetworking.Infrastructure.External;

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
