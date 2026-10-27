using BizConnect.CommunityEvent.Domain;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed record SurveyMemberPage(Guid[] CompanyIds, Guid[] AccountIds, bool HasMore);

public sealed class SurveyAudienceDirectory(IHttpClientFactory clients, CommunityPrivateClient tokens,
    IConfiguration config, IHostEnvironment environment) : ISurveyAudienceDirectory
{
    public async Task<SurveyMemberPage> PageAsync(Survey survey, int page, CancellationToken ct)
    {
        if (page is < 1 or > 10000) throw new ExternalDependencyUnavailableException();
        var packages = survey.Audiences.Where(a => a.AudienceType == SurveyAudienceType.MEMBERSHIP_PACKAGE).Select(a => a.AudienceId!.Value).ToArray();
        // An empty or unsupported audience must never broaden to all members.
        if (survey.Audiences.Count == 0 || survey.Audiences.Any(a => a.AudienceType is not (SurveyAudienceType.ALL_MEMBERS or SurveyAudienceType.MEMBERSHIP_PACKAGE)))
            throw new ExternalDependencyUnavailableException();
        var filter = string.Concat(packages.Select(id => $"&packageIds={id:D}"));
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(endpoint, $"api/internal/community/tenants/{survey.TenantId:D}/member-owner-accounts?page={page}{filter}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(survey.TenantId, "company-membership-service"));
        try
        {
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(SurveyAudienceDirectory)), request, ct, maxBytes: 524288)
                ?? throw new ExternalDependencyUnavailableException();
            var data = json.RootElement;
            if (data.GetProperty("tenantId").GetGuid() != survey.TenantId || data.GetProperty("page").GetInt32() != page)
                throw new ExternalDependencyUnavailableException();
            var companies = Ids(data.GetProperty("companyIds"));
            var accounts = Ids(data.GetProperty("accountIds"));
            return new(companies, accounts, data.GetProperty("hasMore").GetBoolean());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { throw new ExternalDependencyUnavailableException(); }
    }

    private static Guid[] Ids(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > 1000) throw new ExternalDependencyUnavailableException();
        var ids = element.EnumerateArray().Select(x => x.GetGuid()).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length) throw new ExternalDependencyUnavailableException();
        return ids;
    }

    public async Task<IReadOnlyList<Guid>> CompaniesAsync(Survey survey, CancellationToken ct)
    {
        var ids = new HashSet<Guid>();
        // Bound one results request; unavailable denominator does not hide historical answers.
        for (var page = 1; page <= 100; page++)
        {
            var result = await PageAsync(survey, page, ct);
            ids.UnionWith(result.CompanyIds);
            if (!result.HasMore) return ids.ToArray();
        }
        throw new ExternalDependencyUnavailableException();
    }
}

public sealed class SurveyAnnouncementDispatcher(CommunityEventDbContext db, SurveyAudienceDirectory members,
    IHttpClientFactory clients, IConfiguration config, TimeProvider clock, NotificationBrokerPublisher? broker = null)
{
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var message = await db.OutboxMessages.FromSqlInterpolated($"""
            SELECT o.* FROM outbox_messages o
            JOIN surveys s ON s.survey_id = o.aggregate_id
            WHERE o.event_type = 'CommunitySurveyOpened'
              AND (s.status <> {SurveyStatus.OPEN.ToString()} OR s.opens_at IS NULL OR s.opens_at <= {now})
              AND (o.status = {OutboxStatus.PENDING.ToString()} OR (o.status = {OutboxStatus.FAILED.ToString()} AND o.next_attempt_at <= {now}))
            ORDER BY o.occurred_at,o.event_id LIMIT 1 FOR UPDATE OF o SKIP LOCKED
            """).SingleOrDefaultAsync(ct);
        if (message is null) return false;
        try
        {
            using var json = JsonDocument.Parse(message.Payload);
            var fact = json.RootElement;
            var tenant = fact.GetProperty("tenantId").GetGuid();
            var surveyId = fact.GetProperty("surveyId").GetGuid();
            var page = fact.GetProperty("page").GetInt32();
            var original = fact.GetProperty("originalEventId").GetGuid();
            var survey = await db.Surveys.AsNoTracking().Include(s => s.Audiences)
                .SingleOrDefaultAsync(s => s.SurveyId == surveyId && s.TenantId == tenant, ct);
            if (survey is not null && survey.AcceptsResponses(now))
            {
                var recipients = await members.PageAsync(survey, page, ct);
                if (recipients.AccountIds.Length > 0)
                    await NotifyAsync(BatchId(original, page), survey, recipients.AccountIds, ct);
                if (recipients.HasMore)
                {
                    if (page >= 10000) throw new ExternalDependencyUnavailableException();
                    var next = BatchId(original, page + 1);
                    db.OutboxMessages.Add(OutboxMessage.CreatePending(new(next, "CommunitySurveyOpened", 1,
                        JsonSerializer.Serialize(new { tenantId = tenant, surveyId, page = page + 1, originalEventId = original }),
                        clock.GetUtcNow(), "Survey", surveyId)));
                }
            }
            message.MarkPublished(clock.GetUtcNow());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { message.ScheduleRetry("SURVEY_ANNOUNCEMENT_UNAVAILABLE", clock.GetUtcNow()); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task NotifyAsync(Guid eventId, Survey survey, Guid[] recipients, CancellationToken ct)
    {
        if (broker is not null && await broker.TryPublishAsync(eventId,survey.TenantId,"IN_APP",new {
            eventId, topicCode="SURVEY_OPENED", survey.TenantId, title="Khảo sát mới của hiệp hội", body=$"Mời doanh nghiệp tham gia khảo sát: {survey.Title}",
            objectType="SURVEY", objectId=survey.SurveyId, recipientAccountIds=recipients },ct)) return;
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https" ||
            endpoint.AbsolutePath != "/" || endpoint.UserInfo.Length > 0 || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0 ||
            !string.Equals(endpoint.Authority, config["NotificationInApp:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new ExternalDependencyUnavailableException();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
        request.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
        request.Content = JsonContent.Create(new { eventId, topicCode = "SURVEY_OPENED", tenantId = survey.TenantId,
            title = "Khảo sát mới của hiệp hội", body = $"Mời doanh nghiệp tham gia khảo sát: {survey.Title}",
            objectType = "SURVEY", objectId = survey.SurveyId, recipientAccountIds = recipients });
        using var response = await clients.CreateClient(nameof(SurveyAnnouncementDispatcher)).SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    public static Guid BatchId(Guid original, int page) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-survey:{original:D}:{page}")).AsSpan(0, 16));
}

public sealed class SurveyLifecycleWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, TenantWorkScopes tenants,
    ILogger<SurveyLifecycleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
                    var now = clock.GetUtcNow();
                    await db.Surveys.Where(s => s.Status == SurveyStatus.OPEN && s.ClosesAt <= now)
                        .ExecuteUpdateAsync(update => update.SetProperty(s => s.Status, SurveyStatus.CLOSED), ct);
                    if (!string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) || config.GetValue("NotificationBroker:Enabled",false))
                        for (var i = 0; i < 20; i++)
                        {
                            await using var delivery = scopes.CreateAsyncScope();
                            if (!await delivery.ServiceProvider.GetRequiredService<SurveyAnnouncementDispatcher>().DispatchOneAsync(ct)) break;
                        }
                }, () => logger.LogWarning("Survey lifecycle cycle failed for one association; pending notification delivery will retry."), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { logger.LogWarning("Survey lifecycle cycle failed; pending notification delivery will retry."); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }
}
