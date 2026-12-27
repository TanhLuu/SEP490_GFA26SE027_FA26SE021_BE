using BizConnect.Contracts.Notification.V1;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BizConnect.IAM.Infrastructure.External;

public sealed record SignedInSessions(Guid AccountId, IReadOnlyList<Guid> SessionIds);

/// <summary>Reads which accounts lost a session, or were suspended, and what is still signed in on them.</summary>
public sealed class PushSignInReader(IAMDbContext db)
{
    public async Task<IReadOnlyList<Guid>> ChangedAccountsAsync(DateTimeOffset since, CancellationToken ct) =>
        await db.Sessions.AsNoTracking().Where(x => x.RevokedAt > since).Select(x => x.AccountId)
            .Union(db.Accounts.AsNoTracking().Where(x => x.Status == AccountStatus.SUSPENDED && x.StatusChangedAt > since).Select(x => x.AccountId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SignedInSessions>> SignedInAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct)
    {
        // An expired session was not signed out by anyone: that phone keeps its notifications, like before.
        var live = await db.Sessions.AsNoTracking().Where(x => accounts.Contains(x.AccountId) && x.RevokedAt == null)
            .Select(x => new { x.AccountId, x.SessionId }).ToListAsync(ct);
        var sessions = live.ToLookup(x => x.AccountId, x => x.SessionId);
        return accounts.Select(x => new SignedInSessions(x, sessions[x].ToList())).ToList();
    }
}

/// <summary>Reports signed-in sessions to Notification over the delivery channel IAM already uses for account e-mails.</summary>
public sealed class PushSignInReporter(HttpClient http, IOptions<NotificationEmailOptions> options)
{
    public async Task ReportAsync(IReadOnlyList<SignedInSessions> accounts, DateTimeOffset readAt, CancellationToken ct)
    {
        var config = options.Value;
        using var channel = GrpcChannel.ForAddress(config.BaseUrl, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false });
        var request = new KeepSignedInRequest { ReadAtUnixMs = readAt.ToUnixTimeMilliseconds() };
        foreach (var account in accounts)
        {
            var item = new SignedInAccount { AccountId = account.AccountId.ToString("D") };
            item.SessionIds.AddRange(account.SessionIds.Select(x => x.ToString("D")));
            request.Accounts.Add(item);
        }
        await new NotificationPushDevices.NotificationPushDevicesClient(channel).KeepSignedInAsync(request, new Metadata
        {
            { "x-iam-delivery-keyid", config.KeyId },
            { "x-iam-delivery-credential", config.Credential }
        }, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
    }
}

/// <summary>A phone signed out from elsewhere (one session or device, every device, a suspended account, a new password)
/// stops receiving pushes within seconds, without having to open the app. The worker reads the session rows themselves, so
/// every way of revoking a session is covered. Reports are idempotent; an unreachable Notification only delays them.</summary>
public sealed class PushSignInSyncWorker(IServiceScopeFactory scopes, IOptions<NotificationEmailOptions> options, TimeProvider clock,
    ILogger<PushSignInSyncWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    /// <summary>Read again on start, for sign-outs that happened while either service was down.</summary>
    private static readonly TimeSpan Replay = TimeSpan.FromDays(1);
    /// <summary>A revocation is stamped before its transaction commits; reading back a little never misses one.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        var since = clock.GetUtcNow() - Replay;
        var failing = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                since = await SyncAsync(since, stoppingToken) - Overlap;
                if (failing) logger.LogInformation("Signed-out phones are reported to Notification again.");
                failing = false;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                // Never log the exception: it can carry the delivery credential. One line per outage, not one per cycle.
                if (!failing) logger.LogWarning("Signed-out phones could not be reported to Notification; retrying.");
                failing = true;
            }
            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    /// <summary>Reports every account changed since the given time and returns when the reading started.</summary>
    public async Task<DateTimeOffset> SyncAsync(DateTimeOffset since, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<PushSignInReader>();
        var reporter = scope.ServiceProvider.GetRequiredService<PushSignInReporter>();
        var started = clock.GetUtcNow();
        foreach (var accounts in (await reader.ChangedAccountsAsync(since, ct)).Chunk(BatchSize))
        {
            var readAt = clock.GetUtcNow();
            await reporter.ReportAsync(await reader.SignedInAsync(accounts, ct), readAt, ct);
        }
        return started;
    }
}
