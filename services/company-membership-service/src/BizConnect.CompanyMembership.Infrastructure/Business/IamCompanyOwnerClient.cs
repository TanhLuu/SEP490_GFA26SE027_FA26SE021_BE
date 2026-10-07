using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using Microsoft.Extensions.Configuration;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class IamCompanyOwnerClient(HttpClient client, JwtIamCompanyOwnerCredentials credentials,
    IConfiguration configuration) : IIamCompanyOwnerClient, IDisposable
{
    public async Task<CompanyOwnerAccessResult> ExecuteAsync(CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        var authority = configuration["IamOwnerProvisioning:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority)
            || !Uri.TryCreate(configuration["IamOwnerProvisioning:BaseUrl"], UriKind.Absolute, out var uri)
            || uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase)
            || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "IAM_OWNER_DESTINATION_NOT_CONFIGURED");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/company/owner-access"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await credentials.GetAsync(command.CompanyId, ct));
        request.Content = JsonContent.Create(command);
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(503, $"IAM_OWNER_HTTP_{(int)response.StatusCode}");
            var result = await response.Content.ReadFromJsonAsync<CompanyOwnerAccessResult>(cancellationToken: ct);
            if (result is null || result.State is not ("ACTIVE" or "INACTIVE")
                || result.State == "ACTIVE" && (result.AssignmentId is null || result.AssignmentId == Guid.Empty)
                || result.State == "INACTIVE" && (!result.AlreadyApplied || result.AssignmentId is not null))
                throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE");
            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BusinessException(503, "IAM_OWNER_TIMEOUT"); }
        catch (HttpRequestException) { throw new BusinessException(503, "IAM_OWNER_UNAVAILABLE"); }
        catch (JsonException) { throw new BusinessException(503, "IAM_OWNER_INVALID_RESPONSE"); }
    }
    public void Dispose() => client.Dispose();
}
