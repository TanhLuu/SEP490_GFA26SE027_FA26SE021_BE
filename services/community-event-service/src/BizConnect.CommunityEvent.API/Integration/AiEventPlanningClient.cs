using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.External;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class AiEventPlanningClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config,
    IHostEnvironment environment, TimeProvider clock) : IAiEventPlanningClient
{
    public async Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "AiPlanning");
        var format = context.Input.Format ?? "UNSPECIFIED";
        if (format is not ("OFFLINE" or "ONLINE" or "HYBRID" or "UNSPECIFIED") || context.Input.Constraints?.Count > 10)
            throw new ArgumentException("Planning format/constraints exceed the AI contract.");
        var correlation = CommunityHttp.Correlation(accessor);
        var idempotency = CommunityHttp.Header(accessor, "Idempotency-Key");
        using var rsa = RSA.Create();
        var issuer = config["AiServiceAuthentication:Issuer"];
        var audience = config["AiServiceAuthentication:Audience"];
        var kid = config["AiServiceAuthentication:KeyId"];
        try
        {
            if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(kid))
                throw new CryptographicException();
            rsa.ImportFromPem(config["AiServiceAuthentication:PrivateKeyPem"] ?? "");
            if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null) throw new CryptographicException();
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException) { throw new ExternalDependencyUnavailableException(); }
        var key = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } };
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer, Audience = audience, IssuedAt = DateTimeOffset.FromUnixTimeSeconds(now).UtcDateTime,
            NotBefore = DateTimeOffset.FromUnixTimeSeconds(now).UtcDateTime, Expires = DateTimeOffset.FromUnixTimeSeconds(now + 120).UtcDateTime,
            Claims = new Dictionary<string, object> { ["sub"] = "community-event-service", ["service"] = "community-event-service", ["jti"] = Guid.NewGuid().ToString("D") },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256), TokenType = "JWT"
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "internal/ai/events/plan"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Correlation-Id", correlation);
        if (idempotency is not null) request.Headers.Add("Idempotency-Key", idempotency);
        var period = context.Input.PreferredStartsAt is null ? null :
            context.Input.PreferredStartsAt.Value.ToString("O", CultureInfo.InvariantCulture) + " / " + context.Input.PreferredEndsAt!.Value.ToString("O", CultureInfo.InvariantCulture);
        request.Content = JsonContent.Create(new
        {
            tenant_id = context.TenantId, objective = context.Input.Goal, event_format = format, preferred_period = period,
            expected_attendees = context.Input.ExpectedAttendees, constraints = context.Input.Constraints ?? []
        });
        JsonDocument document;
        try { document = await CommunityHttp.JsonAsync(http, request, ct) ?? throw new ExternalDependencyUnavailableException(); }
        catch (UnauthenticatedException) { throw new ExternalDependencyUnavailableException(); }
        catch (ForbiddenException) { throw new ExternalDependencyUnavailableException(); }
        using var json = document;
        try
        {
            var root = json.RootElement;
            if (root.GetProperty("execution_id").GetGuid() == Guid.Empty || root.GetProperty("prompt_key").GetString() != "event.planning"
                || root.GetProperty("prompt_version").GetString() != "v1" || !root.GetProperty("advisory").GetBoolean()
                || !root.GetProperty("human_review_required").GetBoolean()) throw new ExternalDependencyUnavailableException();
            // AI deliberately returns metadata only on replay; never invent a replacement proposal or retry a provider call.
            if (root.GetProperty("duplicate").GetBoolean()) throw new ConflictException();
            if (root.GetProperty("status").GetString() != "SUCCEEDED") throw new ExternalDependencyUnavailableException();
            var proposal = root.GetProperty("proposal");
            var title = Text(proposal, "title", 200); var summary = Text(proposal, "summary", 1000);
            Text(proposal, "rationale", 1000);
            var topics = Strings(proposal.GetProperty("recommended_topics"), 12, 200);
            var checklist = Strings(proposal.GetProperty("planning_checklist"), 30, 1000);
            var risks = Strings(proposal.GetProperty("risks"), 20, 1000);
            var agenda = Array(proposal.GetProperty("agenda"), 20).Select(x =>
            {
                var name = Text(x, "title", 200);
                var description = x.TryGetProperty("description", out var value) && value.ValueKind != JsonValueKind.Null ? Text(x, "description", 1000) : null;
                if (x.TryGetProperty("duration_minutes", out var duration) && duration.ValueKind != JsonValueKind.Null)
                {
                    var minutes = duration.GetInt32();
                    if (minutes is < 1 or > 1440) throw new ExternalDependencyUnavailableException();
                    description = (description is null ? "" : description + " ") + $"({minutes} minutes)";
                }
                // Duration is advisory. Absolute schedule dates require explicit human confirmation.
                return new EventPlanAgendaItem(name, description);
            }).ToArray();
            var audiences = Array(proposal.GetProperty("target_audience"), 20).Select(x =>
            {
                Text(x, "reason", 1000); return Text(x, "segment", 200);
            }).ToArray();
            return EventPlanningValidation.ValidateProposal(new(title, summary, topics, agenda, audiences, checklist, risks));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw new ExternalDependencyUnavailableException(); }
    }
    private static string Text(JsonElement root, string name, int max)
    {
        var value = root.GetProperty(name).GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > max) throw new ExternalDependencyUnavailableException();
        return value;
    }
    private static JsonElement[] Array(JsonElement root, int max)
    {
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() is < 1 || root.GetArrayLength() > max) throw new ExternalDependencyUnavailableException();
        return root.EnumerateArray().ToArray();
    }
    private static string[] Strings(JsonElement root, int max, int length) => Array(root, max).Select(x =>
    {
        var value = x.GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > length) throw new ExternalDependencyUnavailableException();
        return value;
    }).ToArray();
}
