using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;

namespace BizConnect.B2BNetworking.Infrastructure.External;

public sealed class BusinessCardProfiles(PrivateAuthorityClient authority, IHttpContextAccessor context, HttpClient http) : IBusinessCardProfiles
{
    private sealed record CompanyProfile(Guid CompanyId, string DisplayName, string? RepresentativeName, string? LegalName,
        string? TaxId, string? Description, string? Email, string? Phone, string? Address, DateOnly? FoundedDate,
        bool Verified, DateTimeOffset? VerifiedAt);
    private sealed record Industry(Guid IndustryId, string Name);
    private sealed record Envelope(CompanyProfile Company, Industry[] Industries);
    public async Task<BusinessCardDetails> ReadAsync(Guid company, bool own, CancellationToken ct)
    {
        var (endpoint, _) = authority.GetGrpcContext("company-membership-service");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/companies/{company:D}" + (own ? "" : "/public-profile")));
        if (own)
        {
            if (!AuthenticationHeaderValue.TryParse(context.HttpContext?.Request.Headers.Authorization, out var bearer)
                || !string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)) throw new RequestFailure(401, "UNAUTHENTICATED");
            request.Headers.Authorization = bearer;
        }
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) throw new RequestFailure(404, "BUSINESS_CARD_QR_NOT_FOUND");
            if (!response.IsSuccessStatusCode) throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE");
            var data = await response.Content.ReadFromJsonAsync<Envelope>(cancellationToken: ct);
            if (data?.Company is not { } c || c.CompanyId != company || string.IsNullOrWhiteSpace(c.DisplayName)
                || data.Industries is null || data.Industries.Length > 100) throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE");
            return new(c.CompanyId, c.DisplayName, c.RepresentativeName, own ? c.LegalName : null, own ? c.TaxId : null,
                c.Description, c.Email, c.Phone, c.Address, c.FoundedDate, c.Verified || c.VerifiedAt is not null,
                data.Industries.Select(x => new BusinessCardIndustry(x.IndustryId, x.Name)).ToArray());
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE"); }
        catch (Exception e) when (e is HttpRequestException or System.Text.Json.JsonException or NotSupportedException) { throw new RequestFailure(503, "BUSINESS_CARD_PROFILE_UNAVAILABLE"); }
    }
}
