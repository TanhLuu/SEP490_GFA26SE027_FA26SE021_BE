using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Infrastructure.External;
/// <summary>
/// Reads the association document catalog from Company &amp; Membership with Platform's machine credential for one
/// association, for checks that run without a signed-in person. Any failure is "unavailable": nobody is asked for, or
/// suspended over, a document from a guessed catalog. The catalog is the same for every association (Company only checks
/// that the token is bound to the association in the path), so one successful read serves every association for a minute.
/// </summary>
public sealed class AssociationDocumentRequirementsClient(PlatformMachineClient machine) : IAssociationDocumentRequirements
{
    /// <summary>Company's read-only scope for Platform: the document catalog and live usage, never storage changes.</summary>
    public const string CompanyReadScope = "company.tenant-usage.read";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(60);
    private sealed record Catalog(AssociationDocumentType[] Types, DateTimeOffset ReadAt);
    private static volatile Catalog? catalog;

    public async Task<IReadOnlyList<AssociationDocumentType>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        if (catalog is { } cached && DateTimeOffset.UtcNow - cached.ReadAt < Fresh)
            return cached.Types;
        try
        {
            var json = await machine.SendAsync("Company", HttpMethod.Get, $"api/internal/association-document-types/{tenantId:D}", tenantId, CompanyReadScope, null, ct);
            var types = json.Deserialize<AssociationDocumentType[]>(Json) ?? throw new ServiceUnavailableException("The document catalog is unavailable.");
            if (types.Length > 200 || types.Any(x => string.IsNullOrWhiteSpace(x.Code) || x.Code.Length > 80 || string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200))
                throw new ServiceUnavailableException("The document catalog returned invalid data.");
            catalog = new(types, DateTimeOffset.UtcNow);
            return types;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)when (ex is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
        {
            throw new ServiceUnavailableException("The document catalog is unavailable.");
        }
    }
}
