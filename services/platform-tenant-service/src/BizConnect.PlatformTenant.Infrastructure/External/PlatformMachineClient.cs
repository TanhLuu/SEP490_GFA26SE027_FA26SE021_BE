using System.IdentityModel.Tokens.Jwt;
using Grpc.Core;
using Grpc.Net.Client;
using BizConnect.Auth;
using BizConnect.Http;
using Microsoft.IdentityModel.Tokens;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;

using System.Text.Json;
using BizConnect.Contracts.Iam.V1;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.External;
// Independent machine credentials. Only Platform reads the signing key; receivers hold its public key.
public sealed class PlatformMachineClient(HttpClient http, IConfiguration configuration) : IIamTenantAccessService
{
    public sealed record ProvisionedAdministrator(Guid AccountId, bool EmailAccepted);
    public async Task<ProvisionedAdministrator> ProvisionAdministratorAsync(Guid commandId, Guid tenantId, Guid createdByAccountId, string email, string displayName, HttpClient provisioningHttp, CancellationToken ct)
    {
        JsonElement result;
        try
        {
            result = await SendCoreAsync(provisioningHttp, "Iam", HttpMethod.Post, "api/internal/platform-tenant/access/administrator", tenantId, "iam.tenant-access.manage", new { commandId, tenantId, createdByAccountId, email, displayName }, ct);
        }
        catch (HttpRequestException ex)when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            throw new BizConnect.PlatformTenant.Application.Common.ConflictException("The administrator email or request identity is already in use.");
        }

        if (!result.TryGetProperty("accountId", out var id) || !id.TryGetGuid(out var accountId) || accountId == Guid.Empty || !result.TryGetProperty("emailAccepted", out var accepted) || accepted.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new HttpRequestException("IAM returned invalid administrator provisioning metadata.");
        return new(accountId, accepted.GetBoolean());
    }

    public Task PrepareAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct) => ExecuteAsync(new(commandId, accountId, tenantId), "PREPARE", ct);
    public Task ActivateAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct) => ExecuteAsync(new(commandId, accountId, tenantId), "ACTIVATE", ct);
    public async Task ExecuteAsync(AssociationAdminAccessCommand command, string action, CancellationToken ct)
    {
        if (action == "RELEASE")
        {
            try
            {
                await SendAsync("Iam", HttpMethod.Post, "api/internal/platform-tenant/access/administrator/release", command.TenantId, "iam.tenant-access.manage",
                    new { command.CommandId, command.AccountId, command.TenantId, command.LifecycleVersion }, ct);
            }
            catch (HttpRequestException error)when (error.StatusCode == HttpStatusCode.Conflict)
            {
                throw new BizConnect.PlatformTenant.Application.Common.IamCommandRejectedException("ADMIN_RELEASE_REFUSED");
            }

            return;
        }

        if (action is not ("PREPARE" or "ACTIVATE" or "REVOKE"))
            throw new ArgumentException("Invalid tenant access action.", nameof(action));
        var address = GetEndpoint("Iam");
        var token = await CreateTokenAsync("Iam", command.TenantId, "iam.tenant-access.manage", ct);
        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
        var client = new IamTenantAccess.IamTenantAccessClient(channel);
        var headers = new Metadata
        {
            {
                "Authorization",
                $"Bearer {token}"}
        };
        var request = new BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest
        {
            CommandId = command.CommandId.ToString("D"),
            AccountId = command.AccountId.ToString("D"),
            TenantId = command.TenantId.ToString("D"),
            LifecycleVersion = command.LifecycleVersion
        };
        try
        {
            AssociationAdminAccessResponse response = action switch
            {
                "PREPARE" => await client.PrepareAssociationAdminAccessAsync(request, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct),
                "ACTIVATE" => await client.ActivateAssociationAdminAccessAsync(request, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct),
                "REVOKE" => await client.RevokeAssociationAdminAccessAsync(request, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct),
                _ => throw new ArgumentException($"Invalid action '{action}'.", nameof(action))};
            if (!response.Succeeded)
            {
                throw new BizConnect.PlatformTenant.Application.Common.IamCommandRejectedException(response.ErrorCode);
            }
        }
        catch (RpcException ex)
        {
            // Transport failures stay retryable for the outbox; other gRPC errors are rejections.
            var transient = ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented;
            throw new HttpRequestException($"IAM gRPC error: {ex.StatusCode}", ex, transient ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.BadRequest);
        }
    }

    public Uri GetEndpoint(string destination)
    {
        var root = configuration[$"PlatformIntegration:{destination}BaseUrl"];
        // The local AI service is plain HTTP on loopback; the same opt-in as the other AI clients applies.
        if (!TrustedEndpoint.TryResolve(root, null, new TrustedEndpointOptions
            {
                RequireAllowedAuthority = false,
                AllowLocalHttp = destination == "Ai" && configuration.GetValue("AiEntitlement:AllowLocalHttp", false),
                IsDevelopment = configuration["ASPNETCORE_ENVIRONMENT"] == "Development"
            }, out var address))
            throw new HttpRequestException("Service transport is not configured.", null, HttpStatusCode.ServiceUnavailable);
        return address;
    }

    public Task<string> CreateTokenAsync(string destination, Guid tenantId, string scope, CancellationToken ct) =>
        tenantId == Guid.Empty ? throw new InvalidOperationException("Invalid service destination.") : CreateTokenCoreAsync(destination, tenantId, scope, ct);

    /// <summary>A token with no tenant binding, for a call whose subject is the platform itself (e.g. a notice to Super Admins).</summary>
    public Task<string> CreatePlatformTokenAsync(string destination, string scope, CancellationToken ct) => CreateTokenCoreAsync(destination, null, scope, ct);

    private async Task<string> CreateTokenCoreAsync(string destination, Guid? tenantId, string scope, CancellationToken ct)
    {
        var issuer = configuration["PlatformServiceCredentials:Issuer"];
        var kid = configuration["PlatformServiceCredentials:KeyId"];
        var keyPath = configuration["PlatformServiceCredentials:PrivateKeyPath"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(keyPath))
            throw new HttpRequestException("Service credentials are not configured.", null, HttpStatusCode.ServiceUnavailable);
        RsaSecurityKey signing;
        try
        {
            signing = await SigningKeys.LoadAsync(keyPath, kid, ct);
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException)
        {
            throw new InvalidOperationException("Invalid machine signing key.", e);
        }
        var now = DateTime.UtcNow;
        var claims = new List<Claim>
        {
            new Claim("sub", "platform-tenant-service"),
            new Claim("service", "platform-tenant-service"),
            new Claim("scope", scope),
            new Claim("jti", Guid.NewGuid().ToString()),
            new Claim("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };
        if (tenantId is { } tenant)
            claims.Insert(3, new Claim("tenant_id", tenant.ToString()));
        var audience = destination switch
        {
            "Iam" => "iam-service",
            "Billing" => "billing-payment-service",
            "Community" => "community-event-service",
            "Company" => "company-membership-service",
            "Ai" => "ai-service",
            "Notification" => "notification-service",
            _ => destination
        };
        var token = new JwtSecurityToken(issuer, audience, claims, now, now.AddMinutes(2), SigningKeys.Credentials(signing));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<JsonElement> SendAsync(string destination, HttpMethod method, string path, Guid tenantId, string scope, object? body, CancellationToken ct) => await SendCoreAsync(http, destination, method, path, tenantId, scope, body, ct);
    private async Task<JsonElement> SendCoreAsync(HttpClient transport, string destination, HttpMethod method, string path, Guid tenantId, string scope, object? body, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || destination is not ("Iam" or "Billing" or "Community" or "Company" or "Ai" or "Notification"))
            throw new InvalidOperationException("Invalid service destination.");
        var address = GetEndpoint(destination);
        var tokenString = await CreateTokenAsync(destination, tenantId, scope, ct);
        using var request = new HttpRequestMessage(method, new Uri(address, path));
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenString);
        if (body is not null)
            request.Content = System.Net.Http.Json.JsonContent.Create(body);
        using var response = await transport.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{destination} returned {(int)response.StatusCode}{await ErrorCodeAsync(response, ct)}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(block, ct)) > 0)
        {
            if (buffer.Length + read > 65536)
                throw new InvalidOperationException("Service response exceeds its contract.");
            buffer.Write(block, 0, read);
        }

        using var json = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
        return json.RootElement.Clone();
    }

    // Only the receiver's error code (e.g. " (UNAUTHENTICATED)") is kept for diagnostics; the body itself is never logged.
    private static async Task<string> ErrorCodeAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var block = new byte[4096];
            var length = await stream.ReadAtLeastAsync(block, block.Length, throwOnEndOfStream: false, ct);
            using var json = JsonDocument.Parse(block.AsMemory(0, length));
            foreach (var name in new[] { "code", "title" })
                if (json.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                    && System.Text.RegularExpressions.Regex.IsMatch(value.GetString()!, "^[A-Z][A-Z0-9_]{1,63}$"))
                    return $" ({value.GetString()})";
        }
        catch (Exception e) when (e is JsonException or IOException or HttpRequestException) { }
        return "";
    }
}
