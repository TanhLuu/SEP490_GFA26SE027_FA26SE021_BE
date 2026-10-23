using System.Text.Json;
using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record ServiceCapabilityManifest(int SchemaVersion, string ServiceCode,
    IReadOnlyList<CatalogCapability> Features, IReadOnlyList<CatalogCapability> Quotas);

public sealed record ServiceCatalogDefinition(IReadOnlyList<CatalogCapability> Features,
    IReadOnlyList<CatalogCapability> Quotas);

// Versioned service declarations are embedded at build time. This is not live discovery,
// and an unreachable backend must not change which purchased capabilities are supported.
public static class ServiceCapabilityCatalog
{
    private static readonly string[] Owners =
        ["company-membership-service", "community-event-service", "ai-service", "b2b-networking-service", "insights-audit-service"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static ServiceCatalogDefinition LoadEmbedded()
    {
        var assembly = typeof(ServiceCapabilityCatalog).Assembly;
        var manifests = Owners.Select(owner =>
        {
            using var stream = assembly.GetManifestResourceStream($"PackageCatalog.{owner}.json")
                ?? throw new InvalidOperationException($"Missing package capability manifest for {owner}.");
            return Read(owner, stream);
        }).ToArray();
        return Aggregate(manifests);
    }

    public static ServiceCapabilityManifest Read(string expectedService, Stream stream)
    {
        var manifest = JsonSerializer.Deserialize<ServiceCapabilityManifest>(stream, Json)
            ?? throw new InvalidOperationException("Empty package capability manifest.");
        if (manifest.SchemaVersion != 1 || manifest.ServiceCode != expectedService)
            throw new InvalidOperationException("Invalid package capability manifest version or owner.");
        return manifest;
    }

    public static ServiceCatalogDefinition Aggregate(IEnumerable<ServiceCapabilityManifest> manifests)
    {
        var owners = new HashSet<string>(StringComparer.Ordinal);
        var codes = new HashSet<string>(StringComparer.Ordinal);
        var features = new List<CatalogCapability>();
        var quotas = new List<CatalogCapability>();
        var pendingQuotas = new List<CatalogCapability>();
        foreach (var manifest in manifests)
        {
            if (manifest is null || manifest.SchemaVersion != 1 || !Owners.Contains(manifest.ServiceCode, StringComparer.Ordinal)
                || !owners.Add(manifest.ServiceCode) || manifest.Features is null || manifest.Quotas is null)
                throw new InvalidOperationException("Invalid or duplicate package capability manifest.");
            var ownedFeatures = new Dictionary<string, CatalogCapability>(StringComparer.Ordinal);
            foreach (var feature in manifest.Features)
            {
                Validate(feature, codes);
                if (feature.Unit is not null || feature.FeatureCode is not null ||
                    feature.IsCore && (manifest.ServiceCode != "company-membership-service" || feature.Code != "MEMBERSHIP_ACTIVATION"))
                    throw new InvalidOperationException("A package feature cannot declare a quota unit or parent.");
                ownedFeatures.Add(feature.Code, feature);
                features.Add(feature);
            }
            foreach (var quota in manifest.Quotas)
            {
                Validate(quota, codes);
                if (quota.IsCore || string.IsNullOrWhiteSpace(quota.Unit) || quota.FeatureCode is null)
                    throw new InvalidOperationException("A quota must belong to a feature in its owning service manifest.");
                pendingQuotas.Add(quota);
            }
        }
        foreach (var quota in pendingQuotas)
        {
            // A capability may be enforced by several services; each owns its own quota.
            if (!features.Any(feature => feature.Code == quota.FeatureCode))
                throw new InvalidOperationException("A quota must reference an implemented feature.");
            quotas.Add(quota);
        }
        if (!owners.SetEquals(Owners))
            throw new InvalidOperationException("The service package capability catalog is incomplete.");
        return new(features.AsReadOnly(), quotas.AsReadOnly());
    }

    private static void Validate(CatalogCapability? capability, HashSet<string> codes)
    {
        if (capability is null || string.IsNullOrWhiteSpace(capability.Code)
            || capability.Code.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_'))
            || !codes.Add(capability.Code) || string.IsNullOrWhiteSpace(capability.Name)
            || string.IsNullOrWhiteSpace(capability.Description) || string.IsNullOrWhiteSpace(capability.Consumer))
            throw new InvalidOperationException("Invalid or duplicate package capability declaration.");
    }
}
