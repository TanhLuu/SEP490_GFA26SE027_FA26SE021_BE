using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.Http;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public static class CommunityHttp
{
    public static Uri Endpoint(IConfiguration config, IHostEnvironment environment, string section)
    {
        // This service compared the authority ordinally (case-sensitive), which is stricter; keep it that way.
        if (!TrustedEndpoint.TryResolve(config[section + ":BaseUrl"], config[section + ":AllowedAuthority"], new TrustedEndpointOptions
            {
                AllowLocalHttp = config.GetValue<bool>(section + ":AllowLocalHttp"),
                IsDevelopment = environment.IsDevelopment(),
                LocalHosts = ["company-membership-service", "platform-tenant-service"],
                AuthorityComparison = StringComparison.Ordinal
            }, out var uri))
            throw new ExternalDependencyUnavailableException();
        return uri;
    }

    public static string Correlation(IHttpContextAccessor accessor)
    {
        var incoming = Header(accessor, "X-Correlation-Id");
        if (incoming is not null)
            return incoming;
        var context = accessor.HttpContext ?? throw new UnauthenticatedException();
        const string key = "Community.Integration.Correlation";
        if (context.Items[key] is not string value)
            context.Items[key] = value = Guid.NewGuid().ToString("D");
        return value;
    }

    public static string? Header(IHttpContextAccessor accessor, string name)
    {
        var values = accessor.HttpContext?.Request.Headers[name];
        if (values is null || values.Value.Count == 0)
            return null;
        if (values.Value.Count != 1 || !Regex.IsMatch(values.Value[0] ?? "", @"\A[A-Za-z0-9._:-]{1,128}\z"))
            throw new ArgumentException("Invalid integration header.");
        return values.Value[0];
    }

    public static async Task<JsonDocument?> JsonAsync(HttpClient http, HttpRequestMessage request, CancellationToken ct, bool missing = false, int maxBytes = 131072)
    {
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthenticatedException();
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new ForbiddenException();
            if (response.StatusCode == HttpStatusCode.Conflict)
                throw new ConflictException();
            if (missing && response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
                return null;
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > maxBytes || response.Content.Headers.ContentType?.MediaType != "application/json")
                throw new ExternalDependencyUnavailableException();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var bytes = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(bytes, ct)) > 0)
            {
                if (buffer.Length + count > maxBytes)
                    throw new ExternalDependencyUnavailableException();
                buffer.Write(bytes, 0, count);
            }

            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new ExternalDependencyUnavailableException();
        }
        catch (Exception e)when (e is HttpRequestException or JsonException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }
}
