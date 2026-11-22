using System.Diagnostics;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.Contracts.Company.V1;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.External;

/// <summary>Shares only an in-flight service-authorized read, never actor state or a DbContext. No TTL.</summary>
public sealed class CompanyDirectoryReader(IServiceScopeFactory scopes, IConfiguration config,
    IHostApplicationLifetime lifetime, ILogger<CompanyDirectoryReader> logger)
{
    private readonly object gate = new();
    private Task<IReadOnlyList<CompanySnapshot>>? running;

    public Task<IReadOnlyList<CompanySnapshot>> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (running is null || running.IsCompleted) running = FetchAsync();
            return running.WaitAsync(ct);
        }
    }

    private async Task<IReadOnlyList<CompanySnapshot>> FetchAsync()
    {
        var limit = config.GetValue("B2BAuthorities:DirectoryMaxPages", 10);
        if (limit is < 1 or > 100) throw new RequestFailure(503, "COMPANY_SYNC_LIMIT_INVALID");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        await using var scope = scopes.CreateAsyncScope();
        var http = scope.ServiceProvider.GetRequiredService<PrivateAuthorityClient>();
        var (endpoint, token) = http.GetGrpcContext("company-membership-service");
        using var channel = http.Channel(endpoint);
        var client = new CompanyB2BDirectoryService.CompanyB2BDirectoryServiceClient(channel);
        var headers = new Metadata { { "Authorization", $"Bearer {token}" } };
        var snapshots = new List<CompanySnapshot>();
        var timer = Stopwatch.StartNew();
        var tokenAge = Stopwatch.StartNew();
        var bytes = 0;
        Guid? after = null;
        try
        {
            for (var page = 0; page <= limit; page++)
            {
                // The service token is short lived; refresh it without opening a new channel each page.
                if (tokenAge.Elapsed > TimeSpan.FromSeconds(90))
                {
                    headers = new Metadata { { "Authorization", $"Bearer {http.GetGrpcContext("company-membership-service").Token}" } };
                    tokenAge.Restart();
                }
                var pageTimer = Stopwatch.StartNew();
                var result = await client.GetCompanyPageAsync(new GetCompanyPageRequest { After = after?.ToString("D") ?? "", Size = 100 },
                    headers, deadline: http.Deadline, cancellationToken: timeout.Token);
                var rpcMs = pageTimer.Elapsed.TotalMilliseconds;
                bytes += result.CalculateSize();
                var rows = result.Snapshots.Select(CompanyAuthority.MapSnapshot).ToArray();
                var ids = rows.Select(x => x.CompanyId).ToArray();
                logger.LogDebug("B2B directory page {Page}: {Rows} snapshots, {Bytes} bytes, gRPC {RpcMs} ms, map {MapMs} ms",
                    page, ids.Length, result.CalculateSize(), rpcMs, pageTimer.Elapsed.TotalMilliseconds - rpcMs);
                if (ids.Length > 100 || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length || ids.Any(x => after is not null && x.CompareTo(after.Value) <= 0))
                    throw new RequestFailure(503, "COMPANY_INVALID_PAGE");
                if (ids.Length == 0) break;
                if (page == limit) throw new RequestFailure(503, "COMPANY_SYNC_LIMIT_EXCEEDED");
                snapshots.AddRange(rows);
                after = ids.Max();
                if (ids.Length < 100) break;
            }
            logger.LogDebug("B2B directory source read: {Snapshots} snapshots, {Bytes} bytes, {ElapsedMs} ms",
                snapshots.Count, bytes, timer.Elapsed.TotalMilliseconds);
            return snapshots;
        }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }
        catch (FormatException) { throw new RequestFailure(503, "COMPANY_INVALID_SNAPSHOT"); }
    }
}
