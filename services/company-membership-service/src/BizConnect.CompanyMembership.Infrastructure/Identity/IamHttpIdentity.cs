using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using Microsoft.Extensions.Configuration;
namespace BizConnect.CompanyMembership.Infrastructure.Identity;

// Only the audited local IAM authority is supported here. A different deployment authority
// requires an explicit approved destination contract; HTTPS alone is not a credential-egress allowlist.
public sealed class IamHttpIdentity(HttpClient client, string? baseUrl, IConfiguration configuration) : IIamIdentity, IDisposable
{
    private readonly IamTokenValidator tokens = new(configuration);
    private Uri BaseUri()
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "localhost" || uri.Port != 5100 || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
        return uri;
    }
    private async Task<JsonDocument> GetAsync(string token, string path, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri(), path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw new BusinessException(401, "UNAUTHORIZED");
            if (response.StatusCode == HttpStatusCode.Forbidden) throw new BusinessException(403, "IAM_ACCESS_DENIED");
            if (response.StatusCode != HttpStatusCode.OK) throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE");
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE"); }
        catch (HttpRequestException) { throw new BusinessException(503, "IAM_DEPENDENCY_UNAVAILABLE"); }
        catch (JsonException) { throw new BusinessException(503, "IAM_INVALID_RESPONSE"); }
    }
    public async Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct)
    {
        var expectedAccount = await tokens.AccountAsync(bearer, ct);
        using var json = await GetAsync(bearer, "/api/accounts/me", ct);
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("accountId", out var id) || id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var accountId) || accountId == Guid.Empty ||
            !root.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.String ||
            !root.TryGetProperty("emailVerifiedAt", out var verified))
            throw new BusinessException(503, "IAM_INVALID_RESPONSE");
        if (accountId != expectedAccount || status.GetString() != "ACTIVE") throw new BusinessException(401, "UNAUTHORIZED");
        if (verified.ValueKind == JsonValueKind.Null) return new(accountId, false);
        if (verified.ValueKind != JsonValueKind.String || !verified.TryGetDateTimeOffset(out _)) throw new BusinessException(503, "IAM_INVALID_RESPONSE");
        return new(accountId, true);
    }
    public async Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct)
    {
        await tokens.AccountAsync(bearer, ct);
        Rules.Require(scopeType == "PLATFORM" && scopeId is null ||
            scopeType is "TENANT" or "COMPANY" or "UNIT" && scopeId is not null && scopeId != Guid.Empty,
            403, "SYSTEM_ROLE_SCOPE_REQUIRED");
        var path = "/api/accounts/me/permissions?scopeType=" + scopeType + (scopeId is null ? "" : "&scopeId=" + scopeId.Value.ToString("D"));
        using var json = await GetAsync(bearer, path, ct);
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("scopeType", out var type) || type.ValueKind != JsonValueKind.String ||
            type.GetString() != scopeType || !root.TryGetProperty("scopeId", out var id) ||
            (scopeId is null ? id.ValueKind != JsonValueKind.Null : id.ValueKind != JsonValueKind.String || !id.TryGetGuid(out var actual) || actual != scopeId) ||
            !root.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1)
            throw new BusinessException(503, "IAM_INVALID_RESPONSE");
        var result = new List<IamRole>();
        foreach (var role in roles.EnumerateArray())
        {
            if (role.ValueKind != JsonValueKind.Object || !role.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.String ||
                !role.TryGetProperty("type", out var kind) || kind.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(code.GetString()) || code.GetString()!.Length > 100 || kind.GetString() is not ("SYSTEM" or "CUSTOM"))
                throw new BusinessException(503, "IAM_INVALID_RESPONSE");
            result.Add(new(code.GetString()!, kind.GetString()!));
        }
        return new(scopeType, scopeId, result);
    }
    public void Dispose() => client.Dispose();
}
