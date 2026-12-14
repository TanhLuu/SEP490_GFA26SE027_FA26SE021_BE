using System.Net.Http.Headers;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class CommunityParticipantNames(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment) : IParticipantDirectory
{
    public async Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenant, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/association-admins"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
        using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(CommunityParticipantNames)), request, ct, maxBytes: 65536)
            ?? throw new ExternalDependencyUnavailableException();
        var ids = System.Text.Json.JsonSerializer.Deserialize<Guid[]>(json.RootElement.GetRawText());
        if (ids is not { Length: > 0 } || ids.Contains(Guid.Empty))
            throw new ExternalDependencyUnavailableException();
        return ids;
    }

    public async Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct)
    {
        if (memberships.Length + companies.Length == 0)
            return[];
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/participant-names"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
        request.Content = JsonContent.Create(new { membershipIds = memberships, companyIds = companies });
        try
        {
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(CommunityParticipantNames)), request, ct, maxBytes: 131072) ?? throw new ExternalDependencyUnavailableException();
            var result = System.Text.Json.JsonSerializer.Deserialize<ParticipantName[]>(json.RootElement.GetRawText(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false) } }) ?? throw new ExternalDependencyUnavailableException();
            if (result.Length > 100 || result.Any(r => r.CompanyId == Guid.Empty || !companies.Contains(r.CompanyId) && !(r.MembershipId is { } id && memberships.Contains(id))))
                throw new ExternalDependencyUnavailableException();
            return result;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
