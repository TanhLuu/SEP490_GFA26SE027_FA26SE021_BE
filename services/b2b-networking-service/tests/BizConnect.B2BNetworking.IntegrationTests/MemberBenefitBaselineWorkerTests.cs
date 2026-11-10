using System.Collections.Concurrent;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MemberBenefitBaselineWorkerTests
{
    [Fact]
    public async Task Reconciles_stale_membership_and_keeps_syncing_active_members_on_later_polls()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = Guid.NewGuid();
        var active = Guid.NewGuid();
        var cancelled = Guid.NewGuid();
        var stale = Guid.NewGuid();
        var boundary = new Boundary(active, stale);
        var services = new ServiceCollection();
        services.AddDbContext<B2BNetworkingDbContext>(options => options.UseSqlite(connection));
        services.AddSingleton<IMemberBenefitBoundary>(boundary);
        services.AddScoped<ICompanyAuthority>(provider => new Authority(provider.GetRequiredService<B2BNetworkingDbContext>()));
        await using var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
            await db.Database.EnsureCreatedAsync();
            foreach (var (company, status) in new[] { (active, "ACTIVE"), (cancelled, "CANCELLED"), (stale, "ACTIVE") })
            {
                var need = new BusinessNeed
                {
                    BusinessNeedId = Guid.NewGuid(), CompanyId = company, Title = "Existing business need",
                    Status = BusinessNeedStatus.ACTIVE, ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
                    Scopes = [new() { TenantId = tenant }]
                };
                db.BusinessNeeds.Add(need);
                db.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Status = status });
            }
            await db.SaveChangesAsync();
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MembershipBenefits:BaselineWorkerEnabled"] = "true",
            ["MembershipBenefits:BaselinePollSeconds"] = "1",
            ["MembershipBenefits:BaselineBatchSize"] = "50"
        }).Build();
        using var worker = new MemberBenefitBaselineWorker(provider.GetRequiredService<IServiceScopeFactory>(), config,
            NullLogger<MemberBenefitBaselineWorker>.Instance);
        await worker.StartAsync(default);
        try
        {
            await boundary.ActivePolledAgain.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally
        {
            await worker.StopAsync(default);
        }

        Assert.True(boundary.Calls[active] >= 2);
        Assert.False(boundary.Calls.ContainsKey(cancelled));
        Assert.Equal(1, boundary.Calls[stale]);
        using var verification = provider.CreateScope();
        var stored = await verification.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>()
            .Memberships.SingleAsync(m => m.CompanyId == stale);
        Assert.Equal("CANCELLED", stored.Status);
    }

    private sealed class Boundary(Guid active, Guid stale) : IMemberBenefitBoundary
    {
        public ConcurrentDictionary<Guid, int> Calls { get; } = new();
        public TaskCompletionSource ActivePolledAgain { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct)
        {
            Assert.Equal("B2B_ACTIVE_BUSINESS_NEED", code);
            Assert.Single(references);
            var count = Calls.AddOrUpdate(company, 1, (_, value) => value + 1);
            if (company == stale) throw new RequestFailure(403, "MEMBERSHIP_NOT_ACTIVE");
            if (company == active && count >= 2) ActivePolledAgain.TrySetResult();
            return Task.CompletedTask;
        }
        public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Authority(B2BNetworkingDbContext db) : ICompanyAuthority
    {
        public async Task<bool> RefreshAsync(Guid company, CancellationToken ct)
        {
            var membership = await db.Memberships.SingleAsync(m => m.CompanyId == company, ct);
            membership.Status = "CANCELLED";
            await db.SaveChangesAsync(ct);
            return true;
        }
        public Task RefreshDirectoryAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
