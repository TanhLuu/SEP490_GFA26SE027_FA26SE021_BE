using BizConnect.CommunityEvent.Domain;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class ArticleAnnouncementDispatcher(CommunityEventDbContext db, CommunityPrivateClient tokens,
    IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, TimeProvider clock, NotificationBrokerPublisher? broker = null)
{
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var message = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT * FROM outbox_messages WHERE event_type = 'CommunityArticlePublished'
            AND payload->>'notifyReaders' = 'true'
            AND (status = {OutboxStatus.PENDING.ToString()} OR (status = {OutboxStatus.FAILED.ToString()} AND next_attempt_at <= {now}))
            ORDER BY occurred_at,event_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (message is null) return false;
        try
        {
            using var payload = JsonDocument.Parse(message.Payload);
            var tenant = payload.RootElement.GetProperty("tenantId").GetGuid();
            var articleId = payload.RootElement.GetProperty("articleId").GetGuid();
            var article = await db.Articles.AsNoTracking()
                .SingleOrDefaultAsync(x=>x.TenantId == tenant && x.ArticleId == articleId,ct);
            var original = payload.RootElement.TryGetProperty("originalEventId",out var origin) ? origin.GetGuid() : message.EventId;
            var page = payload.RootElement.TryGetProperty("page",out var cursor) ? cursor.GetInt32() : 1;
            if(page is < 1 or > 10000) throw new InvalidOperationException();
            // Withdrawn articles do not notify; old outbox documents lack the opt-in marker.
            if (article is not null && article.Status == ArticleStatus.PUBLISHED)
            {
                var company = CommunityHttp.Endpoint(config,environment,"CompanyMembership");
                var notification = broker?.Enabled == true ? null : NotificationEndpoint();
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get,new Uri(company,$"api/internal/community/tenants/{tenant:D}/member-owner-accounts?page={page}"));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",tokens.CreateMachineToken(tenant,"company-membership-service"));
                    using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(ArticleAnnouncementDispatcher)),request,ct,maxBytes:524288)
                        ?? throw new HttpRequestException();
                    if (json.RootElement.GetProperty("tenantId").GetGuid() != tenant) throw new HttpRequestException();
                    var ids = json.RootElement.GetProperty("accountIds").EnumerateArray().Select(x=>x.GetGuid()).Distinct().ToArray();
                    if (ids.Length > 1000 || ids.Any(x=>x == Guid.Empty)) throw new HttpRequestException();
                    if (ids.Length > 0 && !(broker is not null && await broker.TryPublishAsync(BatchId(original,page), tenant, "IN_APP", new {
                        EventId=BatchId(original,page), TopicCode="ARTICLE_PUBLISHED", TenantId=tenant,
                        Title="Hiệp hội có tin tức mới", Body="Mở tin tức để xem bài viết mới của hiệp hội.",
                        ObjectType="ARTICLE", ObjectId=articleId, RecipientAccountIds=ids },ct)))
                    {
                        using var send = new HttpRequestMessage(HttpMethod.Post,new Uri(notification!,"api/internal/notifications/in-app"));
                        send.Headers.Add("X-Community-Delivery-KeyId",config["NotificationInApp:KeyId"]);
                        send.Headers.Add("X-Community-Delivery-Credential",config["NotificationInApp:Credential"]);
                        send.Content = JsonContent.Create(new { EventId=BatchId(original,page), TopicCode="ARTICLE_PUBLISHED", TenantId=tenant,
                            Title="Hiệp hội có tin tức mới", Body="Mở tin tức để xem bài viết mới của hiệp hội.",
                            ObjectType="ARTICLE", ObjectId=articleId, RecipientAccountIds=ids });
                        using var response = await clients.CreateClient(nameof(ArticleAnnouncementDispatcher)).SendAsync(send,ct);
                        response.EnsureSuccessStatusCode();
                    }
                    if (json.RootElement.GetProperty("hasMore").GetBoolean())
                    {
                        if(page == 10000) throw new InvalidOperationException();
                        var next = BatchId(original,page+1);
                        db.OutboxMessages.Add(OutboxMessage.CreatePending(new(next,"CommunityArticlePublished",1,
                            JsonSerializer.Serialize(new { eventId=next,originalEventId=original,tenantId=tenant,articleId,notifyReaders=true,page=page+1 }),
                            clock.GetUtcNow(),"Article",articleId)));
                    }
                }
            }
            message.MarkPublished(clock.GetUtcNow());
        }
        catch (OperationCanceledException) when(ct.IsCancellationRequested) { throw; }
        catch { message.ScheduleRetry("ARTICLE_ANNOUNCEMENT_UNAVAILABLE",clock.GetUtcNow()); }
        await db.SaveChangesAsync(ct); if(tx is not null) await tx.CommitAsync(ct); return true;
    }
    private Uri NotificationEndpoint()
    {
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"],UriKind.Absolute,out var uri) || uri.Scheme != "https"
            || uri.AbsolutePath != "/" || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0
            || !string.Equals(uri.Authority,config["NotificationInApp:AllowedAuthority"],StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException();
        return uri;
    }
    public static Guid BatchId(Guid eventId, int page) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-article:{eventId:D}:{page}")).AsSpan(0,16));
}

public sealed class ArticleAnnouncementWorker(IServiceScopeFactory scopes, IConfiguration config, TenantWorkScopes tenants,
    ILogger<ArticleAnnouncementWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) && !config.GetValue("NotificationBroker:Enabled",false)) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    for(var i=0;i<20;i++)
                    {
                        using var scope = scopes.CreateScope();
                        if(!await scope.ServiceProvider.GetRequiredService<ArticleAnnouncementDispatcher>().DispatchOneAsync(ct)) break;
                    }
                }, () => logger.LogWarning("Article notification cycle failed for one association; pending delivery remains durable."), ct);
            }
            catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
            catch { logger.LogWarning("Article notification cycle failed; pending delivery remains durable."); }
            try { await Task.Delay(TimeSpan.FromSeconds(10),ct); } catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
        }
    }
}
