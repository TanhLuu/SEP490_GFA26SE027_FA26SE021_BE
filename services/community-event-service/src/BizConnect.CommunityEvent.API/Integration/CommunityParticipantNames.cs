using System.Net.Http.Headers;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed record ParticipantName(Guid? MembershipId, Guid CompanyId, string CompanyName, Guid? AccountId, string? AccountName);
public sealed class CommunityParticipantNames(IHttpClientFactory clients, CommunityPrivateClient tokens, IConfiguration config, IHostEnvironment environment)
{
    public async Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct)
    {
        if (memberships.Length + companies.Length == 0) return [];
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/participant-names"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
        request.Content = JsonContent.Create(new { membershipIds = memberships, companyIds = companies });
        try
        {
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(CommunityParticipantNames)), request, ct, maxBytes: 131072)
                ?? throw new ExternalDependencyUnavailableException();
            var result = System.Text.Json.JsonSerializer.Deserialize<ParticipantName[]>(json.RootElement.GetRawText(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) } })
                ?? throw new ExternalDependencyUnavailableException();
            if (result.Length > 100 || result.Any(r => r.CompanyId == Guid.Empty ||
                !companies.Contains(r.CompanyId) && !(r.MembershipId is { } id && memberships.Contains(id)))) throw new ExternalDependencyUnavailableException();
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { throw new ExternalDependencyUnavailableException(); }
    }
}
