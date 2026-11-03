using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.API.Authentication;
/// <summary>Fetches public signing metadata only from the configured IAM HTTPS authority.</summary>
public sealed class IamJwksRetriever(HttpClient http, JwtOptions trust) : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public const string HttpClientName = "IamSigningMetadata";
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(string address, IDocumentRetriever retriever, CancellationToken cancellationToken)
    {
        var endpoint = new Uri(new Uri(trust.IamBaseUrl), ".well-known/jwks.json");
        if (endpoint.Scheme != "https" || address != endpoint.AbsoluteUri)
            throw new InvalidOperationException("Untrusted IAM signing metadata address.");
        using var response = await http.GetAsync(endpoint, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        // Redirects are not followed by the named client, and are never accepted as metadata.
        if (response.StatusCode != System.Net.HttpStatusCode.OK || response.Content.Headers.ContentLength > 65536)
            throw new InvalidOperationException("IAM signing metadata unavailable.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var block = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(block, cancellationToken)) > 0)
        {
            if (buffer.Length + read > 65536)
                throw new InvalidOperationException("IAM signing metadata exceeds limit.");
            buffer.Write(block, 0, read);
        }

        using var document = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 8 });
        var keys = document.RootElement.GetProperty("keys");
        if (keys.ValueKind != JsonValueKind.Array || keys.GetArrayLength() > 16)
            throw new InvalidOperationException("Invalid IAM signing metadata.");
        var configuration = new OpenIdConnectConfiguration
        {
            Issuer = trust.Issuer
        };
        foreach (var entry in keys.EnumerateArray())
        {
            if (entry.GetProperty("kid").GetString() != trust.KeyId)
                continue;
            if (configuration.SigningKeys.Count != 0 || entry.GetProperty("kty").GetString() != "RSA" || entry.GetProperty("use").GetString() != "sig" || entry.GetProperty("alg").GetString() != "RS256" || new[]
            {
                "d",
                "p",
                "q",
                "dp",
                "dq",
                "qi",
                "oth",
                "k"
            }.Any(name => entry.TryGetProperty(name, out _)))
                throw new InvalidOperationException("IAM metadata must contain a unique public RS256 signing key.");
            var parameters = new RSAParameters
            {
                Modulus = Base64UrlEncoder.DecodeBytes(entry.GetProperty("n").GetString()!),
                Exponent = Base64UrlEncoder.DecodeBytes(entry.GetProperty("e").GetString()!)
            };
            using var rsa = RSA.Create();
            rsa.ImportParameters(parameters);
            if (rsa.KeySize < 2048)
                throw new InvalidOperationException("IAM RSA signing key is too weak.");
            configuration.SigningKeys.Add(new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = trust.KeyId });
        }

        if (configuration.SigningKeys.Count != 1)
            throw new InvalidOperationException("Configured IAM signing key not found.");
        return configuration;
    }
}
