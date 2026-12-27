using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class AiKnowledgeClient(HttpClient http, IConfiguration config, IHostEnvironment environment, TimeProvider clock) : IAiKnowledgeClient, IDisposable
{
    private const int MaxPreviewCharacters = 1_000_000;
    /// <summary>A preview returns the whole text of a document; a Vietnamese letter takes up to 3 bytes.</summary>
    public const long MaxResponseBytes = 4L * MaxPreviewCharacters;
    private sealed record IngestResponse(string? DetectedFileType, int ExtractedCharacterCount, int? PageCount);
    private sealed record PreviewResponse(string? Text);
    private sealed record LimitsResponse(int? MaxDocumentPages, int? DocumentCharsPerPage);
    /// <summary>The screen waits for the limits, so a silent AI must not hold it as long as an upload may take.</summary>
    private static readonly TimeSpan LimitsTimeout = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true
    };
    private string SourceType => !string.IsNullOrWhiteSpace(config["AiAssistant:AssociationDocumentSourceType"]) ? config["AiAssistant:AssociationDocumentSourceType"]! : throw new BusinessException(503, "AI_DOCUMENT_SYNC_NOT_CONFIGURED");

    public async Task<KnowledgeIngestResult> UploadAsync(Guid tenant, Guid document, int version, string title, string filename, string contentType, Stream stream, CancellationToken ct)
    {
        try
        {
            using var body = new MultipartFormDataContent();
            body.Add(new StringContent(tenant.ToString("D")), "tenant_id");
            body.Add(new StringContent(SourceType), "source_type");
            body.Add(new StringContent(tenant.ToString("D")), "external_source_id");
            body.Add(new StringContent(document.ToString("D")), "external_document_id");
            body.Add(new StringContent(version.ToString(CultureInfo.InvariantCulture)), "source_version");
            body.Add(new StringContent(title), "title");
            var file = new StreamContent(stream);
            file.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var parsed) ? parsed : new("application/octet-stream");
            body.Add(file, "file", filename);
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "context/files", body);
            using var response = await http.SendAsync(request, ct);
            await CompanyAiTransport.ErrorAsync(response, "AI_DOCUMENT_SYNC_UNAVAILABLE", ct);
            var result = await response.Content.ReadFromJsonAsync<IngestResponse>(Json, ct);
            if (result?.DetectedFileType is null || result.ExtractedCharacterCount <= 0 || result.PageCount < 0)
                throw new BusinessException(503, "AI_DOCUMENT_INVALID_RESPONSE");
            return new(result.ExtractedCharacterCount, result.PageCount, result.DetectedFileType);
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_TIMEOUT");
        }
    }

    public async Task SetActiveAsync(Guid tenant, Guid document, int sourceVersion, bool active, CancellationToken ct)
    {
        try
        {
            using var content = JsonContent.Create(new { tenant_id = tenant, source_type = SourceType, external_source_id = tenant.ToString("D"), external_document_id = document.ToString("D"), source_version = sourceVersion.ToString(CultureInfo.InvariantCulture), is_active = active });
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "context/documents/activation", content);
            using var response = await http.SendAsync(request, ct);
            if (!active && response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return;
            await CompanyAiTransport.ErrorAsync(response, "AI_DOCUMENT_SYNC_UNAVAILABLE", ct);
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_TIMEOUT");
        }
    }

    public async Task PurgeAsync(Guid tenant, Guid document, CancellationToken ct)
    {
        try
        {
            using var content = JsonContent.Create(new { tenant_id = tenant, source_type = SourceType, external_source_id = tenant.ToString("D"), external_document_id = document.ToString("D") });
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "context/documents/purge", content);
            using var response = await http.SendAsync(request, ct);
            await CompanyAiTransport.ErrorAsync(response, "AI_DOCUMENT_SYNC_UNAVAILABLE", ct);
        }
        catch (Exception error)when (error is HttpRequestException or JsonException)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "AI_DOCUMENT_SYNC_TIMEOUT");
        }
    }

    public async Task<KnowledgePageLimit?> PageLimitAsync(Guid tenant, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(LimitsTimeout);
        try
        {
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "assistant/limits", JsonContent.Create(new { tenant_id = tenant }));
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
                return null;
            return await response.Content.ReadFromJsonAsync<LimitsResponse>(Json, timeout.Token) is { MaxDocumentPages: > 0 and var pages, DocumentCharsPerPage: > 0 and var characters }
                ? new(pages, characters)
                : null;
        }
        catch (Exception error) when (error is BusinessException or HttpRequestException or JsonException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    public void Dispose() => http.Dispose();

    public async Task<string> PreviewAsync(Guid tenant, Guid document, int version, string title, string filename, Stream stream, CancellationToken ct)
    {
        try
        {
            using var body = new MultipartFormDataContent();
            body.Add(new StringContent(tenant.ToString("D")), "tenant_id");
            body.Add(new StringContent(SourceType), "source_type");
            body.Add(new StringContent(tenant.ToString("D")), "external_source_id");
            body.Add(new StringContent(document.ToString("D")), "external_document_id");
            body.Add(new StringContent(version.ToString(CultureInfo.InvariantCulture)), "source_version");
            body.Add(new StringContent(title), "title");
            body.Add(new StreamContent(stream), "file", filename);
            using var request = CompanyAiTransport.Request(config, environment, clock, tenant, "context/files/preview", body);
            using var response = await http.SendAsync(request, ct);
            await CompanyAiTransport.ErrorAsync(response, "KNOWLEDGE_DOCUMENT_PREVIEW_UNAVAILABLE", ct);
            var result = await response.Content.ReadFromJsonAsync<PreviewResponse>(Json, ct);
            return result?.Text is { Length: > 0 and <= MaxPreviewCharacters } text ? text
                : throw new BusinessException(503, "KNOWLEDGE_DOCUMENT_PREVIEW_UNAVAILABLE");
        }
        catch (Exception error) when (error is HttpRequestException or JsonException)
        { throw new BusinessException(503, "KNOWLEDGE_DOCUMENT_PREVIEW_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new BusinessException(503, "KNOWLEDGE_DOCUMENT_PREVIEW_TIMEOUT"); }
    }
}
