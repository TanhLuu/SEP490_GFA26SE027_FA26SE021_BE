using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.Infrastructure.Integration;

public sealed class PrivateAuthorityClient(HttpClient http, IConfiguration config, Microsoft.AspNetCore.Http.IHttpContextAccessor? context = null)
{
    internal GrpcChannel Channel(Uri endpoint) => GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
    internal DateTime Deadline => DateTime.UtcNow.Add(http.Timeout);
    public (Uri Endpoint, string Token) GetGrpcContext(string destination, string? scopeClaim = null, Guid? scopeId = null)
    {
        var local = config["B2BAuthorities:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config[$"B2BAuthorities:{destination}:BaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, config[$"B2BAuthorities:{destination}:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(local && uri.Scheme == "http" && (uri.IsLoopback || uri.Host == destination)))) throw Unavailable();
        var issuer = config["B2BServiceAuthentication:Issuer"]; var kid = config["B2BServiceAuthentication:KeyId"]; var pem = config["B2BServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem)) throw Unavailable();
        try
        {
            using var rsa = RSA.Create(); rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048 || !(pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) || pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))) throw Unavailable();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var claims = new Dictionary<string, object> { ["sub"] = "b2b-networking-service", ["service"] = "b2b-networking-service", ["scope"] = "b2b.lookup.read",
                ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") };
            if (scopeClaim is not null && scopeId is not null) claims[scopeClaim] = scopeId.Value.ToString("D");
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = destination, TokenType = "JWT", Claims = claims,
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            return (uri, token);
        }
        catch (Exception error) when (error is CryptographicException or ArgumentException) { throw Unavailable(); }
    }

    public async Task<T> GetAsync<T>(string destination, string path, string? scopeClaim, Guid? scopeId, CancellationToken ct)
    {
        var local = config["B2BAuthorities:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config[$"B2BAuthorities:{destination}:BaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, config[$"B2BAuthorities:{destination}:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(local && uri.Scheme == "http" && (uri.IsLoopback || uri.Host == destination)))) throw Unavailable();
        var issuer = config["B2BServiceAuthentication:Issuer"]; var kid = config["B2BServiceAuthentication:KeyId"]; var pem = config["B2BServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem)) throw Unavailable();
        try
        {
            using var rsa = RSA.Create(); rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048 || !(pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) || pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))) throw Unavailable();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var claims = new Dictionary<string, object> { ["sub"] = "b2b-networking-service", ["service"] = "b2b-networking-service", ["scope"] = "b2b.lookup.read",
                ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") };
            if (scopeClaim is not null && scopeId is not null) claims[scopeClaim] = scopeId.Value.ToString("D");
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = destination, TokenType = "JWT", Claims = claims,
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", context?.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("D"));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 1048576) throw Unavailable();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 1048576) throw Unavailable();
                buffer.Write(block, 0, read);
            }
            return JsonSerializer.Deserialize<T>(buffer.ToArray(), new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) }, MaxDepth = 32 }) ?? throw Unavailable();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (Exception error) when (error is HttpRequestException or JsonException or CryptographicException or ArgumentException) { throw Unavailable(); }
    }
    private static RequestFailure Unavailable() => new(503, "B2B_AUTHORITY_UNAVAILABLE");
}

public sealed class MeetingParticipantVerifier(PrivateAuthorityClient client) : Application.Meetings.IMeetingParticipantVerifier
{
    private sealed record Representation(Guid CompanyId, Guid AccountId, bool Represents);
    public async Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct)
    {
        try
        {
            var (endpoint, token) = client.GetGrpcContext("iam-service", "company_id", company);
            using var channel = client.Channel(endpoint);
            var grpcClient = new BizConnect.Contracts.Iam.V1.IamAccountService.IamAccountServiceClient(channel);
            var headers = new Metadata { { "Authorization", $"Bearer {token}" } };
            var res = await grpcClient.VerifyRepresentationAsync(new BizConnect.Contracts.Iam.V1.VerifyRepresentationRequest
            {
                CompanyId = company.ToString("D"),
                AccountId = account.ToString("D")
            }, headers, deadline: client.Deadline, cancellationToken: ct);
            if (Guid.Parse(res.CompanyId) != company || Guid.Parse(res.AccountId) != account)
                throw new RequestFailure(503, "IAM_INVALID_REPRESENTATION");
            return res.Represents;
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            var result = await client.GetAsync<Representation>("iam-service", $"api/internal/b2b/companies/{company:D}/accounts/{account:D}/representation", "company_id", company, ct);
            if (result.CompanyId != company || result.AccountId != account) throw new RequestFailure(503, "IAM_INVALID_REPRESENTATION");
            return result.Represents;
        }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }
    }
}

public sealed class MemberReferralFeatureGate(PrivateAuthorityClient client) : Application.Networking.IMemberReferralFeatureGate
{
    private sealed record Capability(Guid TenantId, string Code, bool IsEnabled, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
    public async Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        var result = await client.GetAsync<Capability>("platform-tenant-service",
            $"api/internal/package-capabilities/tenants/{tenant:D}/B2B_NETWORKING", "tenant_id", tenant, ct);
        var now = DateTimeOffset.UtcNow;
        if (result.TenantId != tenant || result.Code != "B2B_NETWORKING" || result.EvaluatedAt > now.AddSeconds(15)
            || result.ValidUntil <= result.EvaluatedAt || result.ValidUntil > result.EvaluatedAt.AddSeconds(10) || now >= result.ValidUntil)
            throw new RequestFailure(503, "PLATFORM_INVALID_CAPABILITY");
        if (!result.IsEnabled) throw new RequestFailure(403, "B2B_PACKAGE_DISABLED");
    }
}
