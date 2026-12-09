using BizConnect.CompanyMembership.Domain.Enums;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class AiAssistantClient(HttpClient client, IConfiguration config, IHostEnvironment environment, TimeProvider clock, ICompanyDataStore store, IKnowledgeDocumentStore knowledgeStore, ILogger<AiAssistantClient>? logger = null) : IAiAssistantClient, IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };
    private const int MaxStreamBytes = 1048576;
    private const int MaxAnswerChars = 16000;
    public async Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiReadingProgressSink? onProgress = null)
    {
        var streaming = operation == AiAssistantOperation.Answer && onDelta is not null;
        // Response headers arrive with the first event, so HttpClient.Timeout alone would not bound the whole stream.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (streaming)
            deadline.CancelAfter(client.Timeout);
        try
        {
            var policy = await AssociationKnowledgeActions.ResolvePolicyAsync(store, tenant, ct);
            var documents = await knowledgeStore.KnowledgeDocumentsAsync(tenant, ct);
            var documentIds = AssistantDocumentSelection.Resolve(tenant, input?.DocumentIds, documents);
            var configuredSources = config.GetSection("AiAssistant:SourceTypes").Get<string[]>() ?? [];
            var documentType = config["AiAssistant:AssociationDocumentSourceType"];
            var topK = config.GetValue<int>("AiAssistant:TopK");
            if (string.IsNullOrWhiteSpace(documentType) || !configuredSources.Contains(documentType) || topK <= 0)
                throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
            // Association Q&A has a single source family. Company profiles belong to
            // partner discovery, so configuration cannot expand this chat's scope.
            var sourceTypes = new[]
            {
                documentType
            };
            var path = operation switch
            {
                AiAssistantOperation.Create => "conversations",
                AiAssistantOperation.Answer => streaming ? "assistant/answer/stream" : "assistant/answer",
                AiAssistantOperation.Deactivate => $"conversations/{conversation:D}/deactivate",
                _ => throw new BusinessException(400, "AI_INVALID_REQUEST")};
            object body = operation == AiAssistantOperation.Answer ? new
            {
                tenant_id = tenant,
                external_actor_id = actor.ToString("D"),
                conversation_id = conversation,
                user_message = input!.Message,
                retrieval_query = input.Message[..Math.Min(input.Message.Length, 2048)],
                source_types = sourceTypes,
                top_k = topK,
                no_evidence_message = policy.NoEvidenceMessage,
                association_document_ids = documentIds.Select(x => x.ToString("D")).ToArray(),
                document_selection_ids = input.DocumentIds is null ? null : documentIds.Select(x => x.ToString("D")).ToArray()
            }

            : new
            {
                tenant_id = tenant,
                external_actor_id = actor.ToString("D")
            };
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, path, JsonContent.Create(body, options: Json));
            if (input is not null)
                request.Headers.Add("Idempotency-Key", $"assistant:{actor:D}:{input.ClientRequestId:D}");
            using var response = await client.SendAsync(request, streaming ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, deadline.Token);
            await CompanyAiTransport.ErrorAsync(response, "AI_ASSISTANT_UNAVAILABLE", ct);
            var media = response.Content.Headers.ContentType?.MediaType;
            byte[] bytes;
            if (streaming && media == "text/event-stream")
                bytes = await RelayAsync(response, onDelta!, onProgress, deadline.Token);
            else if (media == "application/json")
                bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token);
            else
                throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            if (operation == AiAssistantOperation.Answer)
            {
                var answer = JsonSerializer.Deserialize<AiAnswerView>(bytes, Json);
                if (answer is null || answer.ExecutionId == Guid.Empty || (!answer.NoEvidence && answer.ExecutionId is null) || answer.Status is not ("SUCCEEDED" or "PENDING" or "RUNNING" or "FAILED" or "CANCELLED") || (answer.Status == "SUCCEEDED" && (string.IsNullOrWhiteSpace(answer.Content) || answer.Content.Length > MaxAnswerChars)) || (answer.Status != "SUCCEEDED" && answer.Content is not null) // No-evidence turns may now be persisted for safe replay. Legacy
 // stateless callers still return null; an empty ID is never valid.
                || (answer.NoEvidence && (answer.Status != "SUCCEEDED" || answer.RetrievedChunkCount != 0)))
                    throw InvalidAnswer("ANSWER_CONTRACT");
                var citations = answer.Citations ?? [];
                if (citations.Count > 32 || (answer.Status != "SUCCEEDED" && citations.Count > 0) || (answer.NoEvidence && citations.Count > 0) || citations.Any(x => string.IsNullOrWhiteSpace(x.Excerpt) || x.Excerpt.Length > 16000 || !double.IsFinite(x.Score) || !sourceTypes.Contains(x.SourceType)))
                    throw InvalidAnswer(citations.Count > 32 ? "EVIDENCE_LIMIT" : "EVIDENCE_CONTRACT");
                if (citations.Any(x => x.Supports is { } supports &&
                        (supports.Count > 8 || supports.Any(text => string.IsNullOrWhiteSpace(text)
                            || answer.Content is null || !answer.Content.Split("\n\n").Contains(text)))))
                    throw InvalidAnswer("EVIDENCE_PARAGRAPH");
                if (answer.ReadCoverage is { } coverage && (coverage.DocumentsSelected < 0 || coverage.DocumentsRead < 0
                    || coverage.DocumentsRead > coverage.DocumentsSelected || coverage.ChunksRead < 0
                    || coverage.ChunksRead > 100 || coverage.ChunksAvailable < coverage.ChunksRead
                    || coverage.ReadCalls is < 0 or > 24))
                    throw InvalidAnswer("READ_COVERAGE");
                // Re-read after the long model call: revocation must also stop publication.
                documents = await knowledgeStore.KnowledgeDocumentsAsync(tenant, ct);
                var mapped = new List<AiCitationView>();
                foreach (var citation in citations)
                {
                    if (citation.ExternalSourceId != tenant.ToString("D") || !Guid.TryParse(citation.ExternalDocumentId, out var documentId))
                        throw InvalidAnswer("EVIDENCE_SCOPE");
                    var owned = documents.SingleOrDefault(x => x.DocumentId == documentId && x.Status == KnowledgeDocumentStatus.ACTIVE) ?? throw InvalidAnswer("DOCUMENT_NOT_ACTIVE_OR_OWNED");
                    if (!documentIds.Contains(documentId)) throw InvalidAnswer("DOCUMENT_NOT_SELECTED");
                    if (citation.SourceVersion != owned.SourceVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        throw InvalidAnswer("DOCUMENT_VERSION_CHANGED");
                    // Replay retains the title actually retrieved, even after a later replacement.
                    mapped.Add(citation with { Title = citation.Title ?? owned.Title });
                }

                return answer with
                {
                    Citations = mapped,
                    Disclaimer = policy.Disclaimer
                };
            }

            var result = JsonSerializer.Deserialize<AiConversationView>(bytes, Json);
            if (result is null || result.ConversationId == Guid.Empty || (conversation is not null && result.ConversationId != conversation) || result.IsActive != (operation == AiAssistantOperation.Create))
                throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            return result;
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new BusinessException(503, "AI_ASSISTANT_UNAVAILABLE");
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "AI_ASSISTANT_TIMEOUT");
        }
    }

    public async Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct)
    {
        try
        {
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "assistant/limits", JsonContent.Create(new { tenant_id = tenant }));
            using var response = await client.SendAsync(request, ct);
            await CompanyAiTransport.ErrorAsync(response, "AI_USAGE_POLICY_NOT_CONFIGURED", ct);
            using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            if (!body.RootElement.GetProperty("max_question_chars").TryGetInt32(out var maximum) || maximum <= 0)
                throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
            return maximum;
        }
        catch (Exception error)when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
        }
    }

    private BusinessException InvalidAnswer(string reason)
    {
        // Log a category only: never the question, document text or credentials.
        logger?.LogWarning("AI assistant response rejected: {Reason}", reason);
        return new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
    }

    /// <summary>Forwards each <c>delta</c> event and returns the JSON of the final <c>done</c> event.</summary>
    private static async Task<byte[]> RelayAsync(HttpResponseMessage response, AiAnswerDeltaSink onDelta, AiReadingProgressSink? onProgress, CancellationToken ct)
    {
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(body, Encoding.UTF8);
        string? name = null;
        var data = new StringBuilder();
        long read = 0;
        var relayed = 0;
        while (await reader.ReadLineAsync(ct)is { } line)
        {
            read += line.Length + 1;
            if (read > MaxStreamBytes)
                throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            if (line.StartsWith("event:", StringComparison.Ordinal))
            {
                name = line[6..].Trim();
                continue;
            }

            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                data.Append(line[5..].TrimStart());
                continue;
            }

            if (line.Length != 0 || name is null)
                continue;
            var payload = data.ToString();
            data.Clear();
            var current = name;
            name = null;
            switch (current)
            {
                case "delta":
                    using (var document = JsonDocument.Parse(payload))
                    {
                        var text = document.RootElement.GetProperty("text").GetString();
                        // Never relay more text than a valid answer may hold.
                        if (string.IsNullOrEmpty(text) || (relayed += text.Length) > MaxAnswerChars)
                            continue;
                        // Final text is published only through done, after the
                        // fresh Company document and owner checks also succeed.
                    }

                    break;
                case "progress":
                    var progress = JsonSerializer.Deserialize<AiReadingProgress>(payload, Json);
                    if (progress is null || progress.Stage is not ("SEARCHING" or "READING" or "SYNTHESIZING")
                        || progress.Completed < 0 || progress.Total < progress.Completed || progress.Total > 24)
                        throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
                    if (onProgress is not null) await onProgress(progress, ct);
                    break;
                case "done":
                    return Encoding.UTF8.GetBytes(payload);
                case "error":
                    using (var failure = JsonDocument.Parse(payload))
                    {
                        var code = failure.RootElement.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                        if (code == "AI_QUESTION_TOO_LONG")
                        {
                            var maximum = failure.RootElement.TryGetProperty("max_question_chars", out var max) && max.TryGetInt32(out var n) && n > 0 ? (int? )n : null;
                            throw new BusinessException(422, code, maximum);
                        }

                        if (code is "AI_RATE_LIMITED" or "AI_BUSY")
                            throw new BusinessException(429, code);
                        if (code is "AI_ASSISTANT_VIETNAMESE_REQUIRED" or "AI_ASSISTANT_SENSITIVE_REQUEST")
                            throw new BusinessException(422, code);
                        if (code == "AI_OUTPUT_TRUNCATED")
                            throw new BusinessException(503, code);
                        if (code is "AI_PROVIDER_TIMEOUT" or "AI_PROVIDER_UNAVAILABLE" or "AI_PROVIDER_DISABLED"
                            or "AI_MODEL_NOT_CONFIGURED" or "AI_CONTEXT_PERSISTENCE_UNAVAILABLE")
                            throw new BusinessException(503, code);
                        throw new BusinessException(503, code == "AI_ASSISTANT_INVALID_RESPONSE" ? code : "AI_ASSISTANT_UNAVAILABLE");
                    }
            }
        }

        throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
    }

    public void Dispose() => client.Dispose();
}
