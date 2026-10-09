using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.Contracts.Ai.V1;
using Grpc.Core;
using Grpc.Net.Client;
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

        var period = context.Input.PreferredStartsAt is null ? null :
            context.Input.PreferredStartsAt.Value.ToString("O", CultureInfo.InvariantCulture) + " / " + context.Input.PreferredEndsAt!.Value.ToString("O", CultureInfo.InvariantCulture);

        try
        {
            var grpcRoot = config["AiPlanning:GrpcBaseUrl"];
            if (string.IsNullOrWhiteSpace(grpcRoot)) throw new RpcException(new Status(StatusCode.Unimplemented, "AI_GRPC_NOT_CONFIGURED"));
            if (!Uri.TryCreate(grpcRoot, UriKind.Absolute, out var grpcEndpoint) || grpcEndpoint.AbsolutePath != "/" || grpcEndpoint.UserInfo.Length != 0 || grpcEndpoint.Query.Length != 0 || grpcEndpoint.Fragment.Length != 0
                || !string.Equals(grpcEndpoint.Authority, config["AiPlanning:AllowedGrpcAuthority"], StringComparison.OrdinalIgnoreCase)
                || !(grpcEndpoint.Scheme == "https" || environment.IsDevelopment() && config["AiPlanning:AllowLocalHttp"] == "true" && grpcEndpoint.Scheme == "http" && (grpcEndpoint.IsLoopback || grpcEndpoint.Host == "ai-service")))
                throw new ExternalDependencyUnavailableException();
            using var channel = GrpcChannel.ForAddress(grpcEndpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new AiInternalService.AiInternalServiceClient(channel);
            var metadata = new Metadata { { "Authorization", $"Bearer {token}" } };
            if (correlation is not null) metadata.Add("x-correlation-id", correlation);
            if (idempotency is not null) metadata.Add("idempotency-key", idempotency);

            var grpcReq = new ProposeEventPlanRequest
            {
                TenantId = context.TenantId.ToString("D"),
                Objective = context.Input.Goal,
                EventFormat = format,
                PreferredPeriod = period ?? string.Empty
            };
            if (context.Input.ExpectedAttendees is not null) grpcReq.ExpectedAttendees = context.Input.ExpectedAttendees.Value;
            if (context.Input.Constraints is not null)
            {
                grpcReq.Constraints.AddRange(context.Input.Constraints);
            }

            var res = await grpcClient.ProposeEventPlanAsync(grpcReq, metadata, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            using var grpcJson = JsonDocument.Parse(JsonSerializer.Serialize(new {
                execution_id = res.ExecutionId, status = res.Status, duplicate = res.Duplicate,
                prompt_key = res.PromptKey, prompt_version = res.PromptVersion, advisory = res.Advisory, human_review_required = res.HumanReviewRequired,
                proposal = new { title = res.ProposalTitle, summary = res.ProposalSummary, rationale = res.ProposalRationale,
                    recommended_topics = res.RecommendedTopics, planning_checklist = res.PlanningChecklist, risks = res.Risks,
                    agenda = res.Agenda.Select(x => new { title = x.Title, description = x.Description.Length == 0 ? null : x.Description, duration_minutes = x.DurationMinutes == 0 ? (int?)null : x.DurationMinutes }),
                    target_audience = res.TargetAudience.Select(x => new { segment = x.Segment, reason = x.Reason }) }
            }));
            return ReadProposal(grpcJson.RootElement);

        }
        catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "internal/ai/events/plan"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Correlation-Id", correlation);
        if (idempotency is not null) request.Headers.Add("Idempotency-Key", idempotency);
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
        return ReadProposal(json.RootElement);
    }
    private static EventPlanProposal ReadProposal(JsonElement root)
    {
        try
        {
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
