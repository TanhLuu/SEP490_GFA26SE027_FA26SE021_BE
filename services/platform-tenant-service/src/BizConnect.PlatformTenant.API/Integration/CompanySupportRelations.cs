using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;

namespace BizConnect.PlatformTenant.API.Integration;
public sealed class CompanySupportRelations(HttpClient http, IHttpContextAccessor accessor, IConfiguration config) : ICompanySupportRelations
{
    public async Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct)
    {
        if (!Uri.TryCreate(config["PlatformIntegration:CompanyBaseUrl"], UriKind.Absolute, out var address) || address.Scheme != "https" || address.AbsolutePath != "/" || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new ServiceUnavailableException("Company support lookup is not configured.");
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(authorization, out var bearer) || !string.Equals(bearer.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(bearer.Parameter))
            throw new ForbiddenException("An authenticated company owner is required.");
        try
        {
            var ids = new HashSet<Guid>();
            foreach (var source in new[]
            {
                "memberships",
                "membership-applications"
            }

            )
            {
                for (var page = 1;; page++)
                {
                    if (page > 100)
                        throw new ServiceUnavailableException("Company support lookup exceeded its bounded page limit.");
                    using var history = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"api/companies/{companyId:D}/{source}?page={page}&pageSize=100"));
                    history.Headers.Authorization = bearer;
                    using var result = await http.SendAsync(history, ct);
                    if (!result.IsSuccessStatusCode)
                        throw new ServiceUnavailableException("Company support lookup is unavailable.");
                    using var rows = JsonDocument.Parse(await result.Content.ReadAsStreamAsync(ct));
                    var items = rows.RootElement.GetProperty("items");
                    foreach (var item in items.EnumerateArray())
                    {
                        var tenant = item.GetProperty("tenantId").GetGuid();
                        if (tenant != Guid.Empty)
                            ids.Add(tenant);
                    }

                    if (items.GetArrayLength() < 100)
                        break;
                }
            }

            return ids;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)when (ex is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException or FormatException or KeyNotFoundException)
        {
            throw new ServiceUnavailableException("Company support lookup is unavailable.");
        }
    }
}
