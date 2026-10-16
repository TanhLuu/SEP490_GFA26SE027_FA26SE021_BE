using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class AiAssistantClient(HttpClient client, IConfiguration config, IHostEnvironment environment,
    TimeProvider clock, ICompanyStore store) : IAiAssistantClient, IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, PropertyNameCaseInsensitive = true };
    private const int MaxStreamBytes = 1048576;
    private const int MaxAnswerChars = 16000;
    public async Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation,
        AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null)
    {
        var streaming = operation == AiAssistantOperation.Answer && onDelta is not null;
        // Response headers arrive with the first event, so HttpClient.Timeout alone would not bound the whole stream.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (streaming) deadline.CancelAfter(client.Timeout);
        try
        {
            var policy = await AssociationKnowledgeService.ResolvePolicyAsync(store, tenant, ct);
            var documents = await store.ListAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct);
            var sourceTypes = config.GetSection("AiAssistant:SourceTypes").Get<string[]>() ?? [];
            var documentType = config["AiAssistant:AssociationDocumentSourceType"];
            var topK = config.GetValue<int>("AiAssistant:TopK");
            if (sourceTypes.Length == 0 || string.IsNullOrWhiteSpace(documentType) || !sourceTypes.Contains(documentType) || topK <= 0)
                throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
            var path = operation switch {
                AiAssistantOperation.Create => "conversations",
                AiAssistantOperation.Answer => streaming ? "assistant/answer/stream" : "assistant/answer",
                AiAssistantOperation.Deactivate => $"conversations/{conversation:D}/deactivate",
                _ => throw new BusinessException(400, "AI_INVALID_REQUEST") };
            object body = operation == AiAssistantOperation.Answer
                ? new { tenant_id = tenant, external_actor_id = actor.ToString("D"), conversation_id = conversation,
                    user_message = input!.Message, retrieval_query = input.Message[..Math.Min(input.Message.Length, 2048)],
                    source_types = sourceTypes, top_k = topK, no_evidence_message = policy.NoEvidenceMessage,
                    association_document_ids = documents.Where(x => x.Status == "ACTIVE").Select(x => x.DocumentId.ToString("D")).ToArray() }
                : new { tenant_id = tenant, external_actor_id = actor.ToString("D") };
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, path, JsonContent.Create(body, options: Json));
            if (input is not null) request.Headers.Add("Idempotency-Key", $"assistant:{actor:D}:{input.ClientRequestId:D}");
            using var response = await client.SendAsync(request,
                streaming ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, deadline.Token);
            await CompanyAiTransport.ErrorAsync(response, "AI_ASSISTANT_UNAVAILABLE", ct);
            var media = response.Content.Headers.ContentType?.MediaType;
            byte[] bytes;
            if (streaming && media == "text/event-stream")
                bytes = await RelayAsync(response, onDelta!, deadline.Token);
            else if (media == "application/json")
                bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token);
            else
                throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            if (operation == AiAssistantOperation.Answer)
            {
                var answer = JsonSerializer.Deserialize<AiAnswerView>(bytes, Json);
                if (answer is null || (!answer.NoEvidence && (answer.ExecutionId is null || answer.ExecutionId == Guid.Empty))
                    || answer.Status is not ("SUCCEEDED" or "PENDING" or "RUNNING" or "FAILED" or "CANCELLED")
                    || (answer.Status == "SUCCEEDED" && (string.IsNullOrWhiteSpace(answer.Content) || answer.Content.Length > MaxAnswerChars))
                    || (answer.Status != "SUCCEEDED" && answer.Content is not null)
                    || (answer.NoEvidence && (answer.Status != "SUCCEEDED" || answer.ExecutionId is not null || answer.RetrievedChunkCount != 0)))
                    throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
                var citations = answer.Citations ?? [];
                if (citations.Count > topK || (answer.Status != "SUCCEEDED" && citations.Count > 0)
                    || (answer.NoEvidence && citations.Count > 0) || citations.Any(x => string.IsNullOrWhiteSpace(x.Excerpt)
                        || x.Excerpt.Length > 16000 || !double.IsFinite(x.Score) || !sourceTypes.Contains(x.SourceType)))
                    throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
                var mapped = new List<AiCitationView>();
                foreach (var citation in citations)
                {
                    if (citation.SourceType != documentType) { mapped.Add(citation); continue; }
                    if (citation.ExternalSourceId != tenant.ToString("D") || !Guid.TryParse(citation.ExternalDocumentId, out var documentId))
                        throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
                    var owned = documents.SingleOrDefault(x => x.DocumentId == documentId)
                        ?? throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
                    // Replay retains the title actually retrieved, even after a later replacement.
                    mapped.Add(citation with { Title = citation.Title ?? owned.Title });
                }
                return answer with { Citations = mapped, Disclaimer = policy.Disclaimer };
            }
            var result = JsonSerializer.Deserialize<AiConversationView>(bytes, Json);
            if (result is null || result.ConversationId == Guid.Empty || (conversation is not null && result.ConversationId != conversation)
                || result.IsActive != (operation == AiAssistantOperation.Create)) throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            return result;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException)
        { throw new BusinessException(503, "AI_ASSISTANT_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new BusinessException(503, "AI_ASSISTANT_TIMEOUT"); }
    }

    /// <summary>Forwards each <c>delta</c> event and returns the JSON of the final <c>done</c> event.</summary>
    private static async Task<byte[]> RelayAsync(HttpResponseMessage response, AiAnswerDeltaSink onDelta, CancellationToken ct)
    {
        await using var body = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(body, Encoding.UTF8);
        string? name = null; var data = new StringBuilder(); long read = 0; var relayed = 0;
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            read += line.Length + 1;
            if (read > MaxStreamBytes) throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
            if (line.StartsWith("event:", StringComparison.Ordinal)) { name = line[6..].Trim(); continue; }
            if (line.StartsWith("data:", StringComparison.Ordinal)) { data.Append(line[5..].TrimStart()); continue; }
            if (line.Length != 0 || name is null) continue;
            var payload = data.ToString(); data.Clear(); var current = name; name = null;
            switch (current)
            {
                case "delta":
                    using (var document = JsonDocument.Parse(payload))
                    {
                        var text = document.RootElement.GetProperty("text").GetString();
                        // Never relay more text than a valid answer may hold.
                        if (string.IsNullOrEmpty(text) || (relayed += text.Length) > MaxAnswerChars) continue;
                        await onDelta(text, ct);
                    }
                    break;
                case "done":
                    return Encoding.UTF8.GetBytes(payload);
                case "error":
                    throw new BusinessException(503, "AI_ASSISTANT_UNAVAILABLE");
            }
        }
        throw new BusinessException(503, "AI_ASSISTANT_INVALID_RESPONSE");
    }
    public void Dispose() => client.Dispose();
}
