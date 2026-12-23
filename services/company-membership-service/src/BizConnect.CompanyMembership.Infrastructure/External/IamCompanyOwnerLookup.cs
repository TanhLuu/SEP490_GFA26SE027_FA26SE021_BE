using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Http;
using Microsoft.Extensions.Configuration;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class IamCompanyOwnerLookup(HttpClient client, JwtIamCompanyOwnerCredentials credentials, IConfiguration configuration) : ICompanyOwnerLookup, ICompanyRepresentativeLookup, IRegistrationApplicantLookup, IDisposable
{
    private sealed record Representative(string? DisplayName);
    public async Task<string?> NameAsync(Guid companyId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Destination(), $"/api/internal/company/{companyId:D}/representative"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetAsync(companyId, ct));
        try
        {
            using var response = await client.SendAsync(request, ct);
            Rules.Require(response.IsSuccessStatusCode, 503, "IAM_OWNER_LOOKUP_UNAVAILABLE");
            var value = await response.Content.ReadFromJsonAsync<Representative>(cancellationToken: ct);
            Rules.Require(value is not null && (value.DisplayName is null || value.DisplayName.Length <= 255 && !value.DisplayName.Any(char.IsControl)), 503, "IAM_OWNER_LOOKUP_INVALID");
            return string.IsNullOrWhiteSpace(value!.DisplayName) ? null : value.DisplayName.Trim();
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_INVALID");
        }
    }

    public async Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty && companyIds.Count is >= 1 and <= 100, 400, "INVALID_OWNER_LOOKUP");
        var uri = Destination();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/company/owner-lookup"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetLookupAsync(tenantId, ct));
        request.Content = JsonContent.Create(new { tenantId, companyIds });
        try
        {
            using var response = await client.SendAsync(request, ct);
            Rules.Require(response.IsSuccessStatusCode, 503, "IAM_OWNER_LOOKUP_UNAVAILABLE");
            var owners = await response.Content.ReadFromJsonAsync<CompanyOwnerRecipient[]>(cancellationToken: ct);
            Rules.Require(owners is not null && owners.All(x => companyIds.Contains(x.CompanyId) && x.AccountId != Guid.Empty && !string.IsNullOrWhiteSpace(x.Email) && x.Email.Length <= 320 && !x.Email.Any(char.IsControl)), 503, "IAM_OWNER_LOOKUP_INVALID");
            return owners!;
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_INVALID");
        }
    }

    private sealed record ApplicantContact(string? Email, string? DisplayName);
    public async Task<RegistrationApplicant?> FindAsync(Guid accountId, CancellationToken ct)
    {
        Rules.Require(accountId != Guid.Empty, 400, "INVALID_APPLICANT_LOOKUP");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Destination(), $"/api/internal/company/applicants/{accountId:D}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetApplicantAsync(accountId, ct));
        try
        {
            using var response = await client.SendAsync(request, ct);
            Rules.Require(response.IsSuccessStatusCode, 503, "IAM_APPLICANT_LOOKUP_UNAVAILABLE");
            var value = await response.Content.ReadFromJsonAsync<ApplicantContact>(cancellationToken: ct);
            Rules.Require(value is not null && (value.Email is null || value.Email.Length is > 0 and <= 320 && !value.Email.Any(char.IsControl)), 503, "IAM_APPLICANT_LOOKUP_INVALID");
            return value!.Email is null ? null : new(accountId, value.Email, value.DisplayName ?? "");
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "IAM_APPLICANT_LOOKUP_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "IAM_APPLICANT_LOOKUP_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "IAM_APPLICANT_LOOKUP_INVALID");
        }
    }

    private Uri Destination()
    {
        if (!TrustedEndpoint.TryResolve(configuration["IamOwnerProvisioning:BaseUrl"], configuration["IamOwnerProvisioning:AllowedAuthority"], TrustedEndpointOptions.HttpsOnly, out var uri))
            throw new BusinessException(503, "IAM_OWNER_DESTINATION_NOT_CONFIGURED");
        return uri;
    }

    private sealed record Admins(Guid[] AccountIds);
    public async Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenantId, CancellationToken ct)
    {
        Rules.Require(tenantId != Guid.Empty, 400, "INVALID_OWNER_LOOKUP");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Destination(), "/api/internal/company/association-admins"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetLookupAsync(tenantId, ct));
        request.Content = JsonContent.Create(new { tenantId });
        try
        {
            using var response = await client.SendAsync(request, ct);
            Rules.Require(response.IsSuccessStatusCode, 503, "ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE");
            var result = await response.Content.ReadFromJsonAsync<Admins>(cancellationToken: ct);
            Rules.Require(result?.AccountIds is { Length: > 0 and <= 1000 } ids && ids.All(x => x != Guid.Empty), 503, "ASSOCIATION_ADMIN_LOOKUP_INVALID");
            return result!.AccountIds.Distinct().ToArray();
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "IAM_OWNER_LOOKUP_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "ASSOCIATION_ADMIN_LOOKUP_INVALID");
        }
    }

    public void Dispose() => client.Dispose();
}
