using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

// Independent machine credentials. Only Platform reads the signing key; receivers hold its public key.
public sealed class PlatformMachineClient(HttpClient http, IConfiguration configuration) : IIamTenantAccessService
{
    public Task PrepareAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct) =>
        ExecuteAsync(new(commandId, accountId, tenantId), "PREPARE", ct);
    public Task ActivateAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct) =>
        ExecuteAsync(new(commandId, accountId, tenantId), "ACTIVATE", ct);
    public async Task ExecuteAsync(AssociationAdminAccessCommand command, string action, CancellationToken ct) =>
        _ = await SendAsync("Iam", HttpMethod.Post, "api/internal/platform-tenant/access", command.TenantId,
            "iam.tenant-access.manage", new { command.CommandId, command.AccountId, command.TenantId, command.LifecycleVersion, Action = action }, ct);

    public async Task<JsonElement> SendAsync(string destination, HttpMethod method, string path, Guid tenantId,
        string scope, object? body, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || destination is not ("Iam" or "Billing")) throw new InvalidOperationException("Invalid service destination.");
        var root = configuration[$"PlatformIntegration:{destination}BaseUrl"];
        if (!Uri.TryCreate(root, UriKind.Absolute, out var address) || address.Scheme != "https"
            || address.AbsolutePath != "/" || address.Query.Length != 0 || address.Fragment.Length != 0 || address.UserInfo.Length != 0)
            throw new HttpRequestException("Service transport is not configured.", null, HttpStatusCode.ServiceUnavailable);
        var issuer = configuration["PlatformServiceCredentials:Issuer"];
        var kid = configuration["PlatformServiceCredentials:KeyId"];
        var keyPath = configuration["PlatformServiceCredentials:PrivateKeyPath"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(keyPath))
            throw new HttpRequestException("Service credentials are not configured.", null, HttpStatusCode.ServiceUnavailable);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(await File.ReadAllTextAsync(keyPath, ct));
        if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null) throw new InvalidOperationException("Invalid machine signing key.");
        var now = DateTime.UtcNow;
        var claims = new[] { new Claim("sub", "platform-tenant-service"), new Claim("service", "platform-tenant-service"),
            new Claim("scope", scope), new Claim("tenant_id", tenantId.ToString()), new Claim("jti", Guid.NewGuid().ToString()),
            new Claim("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64) };
        var key = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } };
        var token = new JwtSecurityToken(issuer, destination == "Iam" ? "iam-service" : "billing-payment-service", claims,
            now, now.AddMinutes(2), new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
        using var request = new HttpRequestMessage(method, new Uri(address, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Service returned {(int)response.StatusCode}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(block, ct)) > 0)
        {
            if (buffer.Length + read > 65536) throw new InvalidOperationException("Service response exceeds its contract.");
            buffer.Write(block, 0, read);
        }
        using var json = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        return json.RootElement.Clone();
    }
}
