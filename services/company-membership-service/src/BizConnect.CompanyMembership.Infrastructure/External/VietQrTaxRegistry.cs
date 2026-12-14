using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Infrastructure.External;
/// <summary>Taxpayer records through VietQR's public business lookup, which republishes the General Department of
/// Taxation's pages (the authority itself offers no API). Only the tax ID leaves the platform, and answers are cached
/// so repeated reviews of the same company do not call out again.</summary>
public sealed class VietQrTaxRegistry(HttpClient client, IMemoryCache cache, IConfiguration configuration) : ITaxRegistry
{
    private static readonly TimeSpan FoundFor = TimeSpan.FromHours(24), MissingFor = TimeSpan.FromHours(1);
    private sealed record Answer(string? Code, Payload? Data, Source? Metadata);
    private sealed record Payload(string? Id, string? Name, string? InternationalName, string? ShortName, string? Address, string? Status);
    private sealed record Source(DateTimeOffset? UpdatedAt);
    private sealed record Cached(TaxRegistryRecord? Record);

    public async Task<TaxRegistryRecord?> FindAsync(string taxId, CancellationToken ct)
    {
        var key = "tax-registry:" + taxId;
        if (cache.TryGetValue(key, out Cached? hit) && hit is not null)
            return hit.Record;
        var baseUrl = new Uri(configuration["TaxRegistry:BaseUrl"] ?? "https://api.vietqr.io/");
        try
        {
            using var response = await client.GetAsync(new Uri(baseUrl, "v2/business/" + Uri.EscapeDataString(taxId)), ct);
            Rules.Require(response.IsSuccessStatusCode, 503, "TAX_REGISTRY_UNAVAILABLE");
            var answer = await response.Content.ReadFromJsonAsync<Answer>(cancellationToken: ct);
            var record = answer switch
            {
                { Code: "51" } => null,
                { Code: "00", Data: { } data } when data.Id == taxId && Text(data.Name) is { } name =>
                    new TaxRegistryRecord(taxId, name, Text(data.InternationalName), Text(data.ShortName), Text(data.Address), Text(data.Status), answer.Metadata?.UpdatedAt),
                _ => throw new BusinessException(503, "TAX_REGISTRY_UNAVAILABLE"),
            };
            cache.Set(key, new Cached(record), record is null ? MissingFor : FoundFor);
            return record;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "TAX_REGISTRY_UNAVAILABLE");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "TAX_REGISTRY_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "TAX_REGISTRY_UNAVAILABLE");
        }
    }

    private static string? Text(string? value) =>
        value?.Trim() is { Length: > 0 and <= 1000 } clean && !clean.Any(char.IsControl) ? clean : null;
}
