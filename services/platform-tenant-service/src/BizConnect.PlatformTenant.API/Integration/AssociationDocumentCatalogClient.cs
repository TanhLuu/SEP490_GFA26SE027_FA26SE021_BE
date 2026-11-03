using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.API.Integration;
/// <summary>
/// Reads the document types the Super Admin shows to associations from Company &amp; Membership, with the caller's own
/// sign-in (like the support lookup). Any failure is "unavailable": a dossier is never checked against a guessed catalog.
/// </summary>
public sealed class AssociationDocumentCatalogClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config) : IAssociationDocumentCatalog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public async Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct)
    {
        if (!Uri.TryCreate(config["PlatformIntegration:CompanyBaseUrl"], UriKind.Absolute, out var address) || address.Scheme != "https" || address.AbsolutePath != "/" || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new ServiceUnavailableException("The document catalog is not configured.");
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(authorization, out var bearer) || !string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(bearer.Parameter))
            throw new ForbiddenException("An authenticated account is required.");
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, "api/association-document-types"));
            request.Headers.Authorization = bearer;
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new ServiceUnavailableException("The document catalog is unavailable.");
            var types = await JsonSerializer.DeserializeAsync<AssociationDocumentType[]>(await response.Content.ReadAsStreamAsync(ct), Json, ct) ?? throw new ServiceUnavailableException("The document catalog is unavailable.");
            if (types.Length > 200 || types.Any(x => string.IsNullOrWhiteSpace(x.Code) || x.Code.Length > 80 || string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200))
                throw new ServiceUnavailableException("The document catalog returned invalid data.");
            return types;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)when (ex is HttpRequestException or JsonException or OperationCanceledException or NotSupportedException)
        {
            throw new ServiceUnavailableException("The document catalog is unavailable.");
        }
    }
}
