using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.External;

/// <summary>Reload the SA-authorized owner dataset on the server; the browser cannot supply OBSERVED labels.</summary>
public sealed class ObservedEngagementTrainingReader(HttpClient http, IHttpContextAccessor context, IConfiguration config)
    : IObservedEngagementTrainingReader
{
    public async Task<AiObservedTrainingData> ReadAsync(string correlation, CancellationToken ct)
    {
        if (!Uri.TryCreate(config["EngagementTraining:InsightsBaseUrl"], UriKind.Absolute, out var root)
            || root.Scheme != "https" || root.AbsolutePath != "/" || root.Query.Length != 0 || root.Fragment.Length != 0
            || root.UserInfo.Length != 0 || !string.Equals(root.Authority, config["EngagementTraining:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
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
                || response.Content.Headers.ContentLength is > 8_000_000)
                throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
            var data = await response.Content.ReadFromJsonAsync<AiObservedTrainingData>(cancellationToken: ct);
            if (data is null || data.Csv is null || data.Csv.Length > 2_000_000) throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE");
            return data;
        }
        catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException)
        { throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new AiAdministrationFailure(503, "AI_TRAINING_DATA_UNAVAILABLE"); }
    }
}
