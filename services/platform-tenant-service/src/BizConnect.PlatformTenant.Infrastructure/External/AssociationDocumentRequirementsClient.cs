using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

namespace BizConnect.PlatformTenant.Infrastructure.External;
/// <summary>
/// Reads the association document catalog from Company &amp; Membership with Platform's machine credential for one
/// association, for checks that run without a signed-in person. Any failure is "unavailable": nobody is asked for, or
/// suspended over, a document from a guessed catalog.
/// </summary>
public sealed class AssociationDocumentRequirementsClient(PlatformMachineClient machine) : IAssociationDocumentRequirements
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public async Task<IReadOnlyList<AssociationDocumentType>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        try
        {
            var json = await machine.SendAsync("Company", HttpMethod.Get, $"api/internal/association-document-types/{tenantId:D}", tenantId, "company.tenant-storage.manage", null, ct);
            var types = json.Deserialize<AssociationDocumentType[]>(Json) ?? throw new ServiceUnavailableException("The document catalog is unavailable.");
            if (types.Length > 200 || types.Any(x => string.IsNullOrWhiteSpace(x.Code) || x.Code.Length > 80 || string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200))
                throw new ServiceUnavailableException("The document catalog returned invalid data.");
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
