using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.Http;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Reload the SA-authorized owner dataset on the server; the browser cannot supply OBSERVED labels.</summary>
public sealed class ObservedEngagementTrainingReader(HttpClient http, IHttpContextAccessor context, IConfiguration config)
    : IObservedEngagementTrainingReader
{
    private const int MaxResponseBytes = 8_000_000;
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);

    public async Task<AiObservedTrainingData> ReadAsync(string correlation, CancellationToken ct)
    {
        if (!TrustedEndpoint.TryResolve(config["EngagementTraining:InsightsBaseUrl"], config["EngagementTraining:AllowedAuthority"], TrustedEndpointOptions.HttpsOnly, out var root))
            throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
        if (!AuthenticationHeaderValue.TryParse(context.HttpContext?.Request.Headers.Authorization.ToString(), out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(authorization.Parameter))
            throw new AiAdministrationFailure(403, "AI_TRAINING_DATA_UNAVAILABLE");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(root, "api/admin/insights/engagement-training-data"));
        request.Headers.Authorization = authorization;
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", correlation);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/json"
                || response.Content.Headers.ContentLength is > MaxResponseBytes)
                throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
            // The length header is optional (chunked responses), so the limit is also enforced while reading.
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var block = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > MaxResponseBytes)
                    throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
                buffer.Write(block, 0, read);
            }
            var data = System.Text.Json.JsonSerializer.Deserialize<AiObservedTrainingData>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), Json);
            if (data is null || data.Csv is null || data.Csv.Length > 2_000_000) throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
            return data;
        }
        catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException)
        { throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE"); }
    }
}
