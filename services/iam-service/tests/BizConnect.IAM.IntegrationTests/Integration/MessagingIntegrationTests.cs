using System.Collections.Concurrent;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using BizConnect.IAM.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Integration;
[Trait("Category", "Persistence")]
public sealed class MessagingIntegrationTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    private AccountApiFactory api = null!;
    private readonly MessagingOptions options = new()
    {
        Enabled = true,
        BatchSize = 2,
        MaxRetryCount = 2
    };
    public async Task InitializeAsync()
    {
        await fixture.InitializeAsync();
        api = new(fixture, authorizationSeed: true);
        using var client = api.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await api.DisposeAsync();
        await fixture.DisposeAsync();
    }

    private sealed class Publisher : IIntegrationEventPublisher
    {
        public bool IsConfigured { get; set; } = true;
        public bool Fail { get; set; }
        public ConcurrentQueue<IntegrationEnvelope> Messages { get; } = new();
        public Func<CancellationToken, Task>? AfterAccept { get; set; }

        public async Task PublishAsync(IntegrationEnvelope e, CancellationToken ct)
        {
            if (Fail)
                throw new InvalidOperationException("secret-provider-detail");
            Messages.Enqueue(e);
            if (AfterAccept is not null)
                await AfterAccept(ct);
        }
    }

    private async Task<Guid> Pending()
    {
        await using var db = fixture.CreateContext();
        var row = new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "AccountRegistered",
            PayloadVersion = 1,
            OccurredAt = api.Clock.GetUtcNow(),
            Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { accountId = Guid.NewGuid() })
        };
        db.OutboxMessages.Add(row);
        await db.SaveChangesAsync();
        return row.EventId;
    }

    private async Task<int> Dispatch(Publisher publisher, CancellationToken ct = default)
    {
        await using var db = fixture.CreateContext();
        return await new OutboxDispatcher(db, publisher, options, api.Clock).DispatchAsync(ct);
    }

    private async Task<OutboxMessage> Row(Guid id)
    {
        await using var db = fixture.CreateContext();
        return await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.EventId == id);
    }

    [Fact]
    [Trait("Suite", "Messaging")]
    public async Task Outbox_publish_retry_and_commit_failure_preserve_delivery_identity()
    {
        var id = await Pending();
        var before = await Row(id);
        var publisher = new Publisher();
        options.Enabled = false;
        Assert.Equal(0, await Dispatch(publisher));
        options.Enabled = true;
        publisher.IsConfigured = false;
        Assert.Equal(0, await Dispatch(publisher));
        Assert.Null((await Row(id)).PublishedAt);
        Assert.Empty(publisher.Messages);
        publisher.IsConfigured = true;
        publisher.Fail = true;
        await Dispatch(publisher);
        var failure = await Row(id);
        Assert.Equal(OutboxMessageStatus.FAILED, failure.Status);
        Assert.Null(failure.PublishedAt);
        Assert.Equal("PUBLISH_FAILED", failure.LastError);
        Assert.Equal(1, failure.RetryCount);
        Assert.Equal(0, await Dispatch(publisher));
        api.Clock.Advance(options.MaxRetryDelay);
        publisher.Fail = false;
        Assert.Equal(1, await Dispatch(publisher));
        Assert.Equal(0, await Dispatch(publisher));
        var row = await Row(id);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, row.Status);
        Assert.NotNull(row.PublishedAt);
        Assert.Equal(before.OccurredAt, row.OccurredAt);
        Assert.Equal(id, Assert.Single(publisher.Messages).EventId);
        Assert.Equal("iam-service", publisher.Messages.Single().ProducerService);
        var exhausted = await Pending();
        publisher.Fail = true;
        await Dispatch(publisher);
        api.Clock.Advance(options.MaxRetryDelay);
        await Dispatch(publisher);
        api.Clock.Advance(options.MaxRetryDelay);
        Assert.Equal(0, await Dispatch(publisher));
        Assert.Equal(2, (await Row(exhausted)).RetryCount);
        Assert.Null((await Row(exhausted)).PublishedAt);
        await AssertCommitAbortRedeliversStableEventId();
    }

    [Fact]
    [Trait("Suite", "Messaging")]
    public async Task Concurrent_dispatchers_skip_locked_rows_and_bound_batches()
    {
        for (var i = 0; i < 5; i++)
            await Pending();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = new Publisher
        {
            AfterAccept = async ct =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(ct);
            }
        };
        var second = new Publisher();
        var task = Dispatch(first);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Assert.Equal(2, await Dispatch(second));
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal(2, await task);
        Assert.Equal(1, await Dispatch(second));
        Assert.Equal(5, first.Messages.Concat(second.Messages).Select(x => x.EventId).Distinct().Count());
    }

    private async Task AssertCommitAbortRedeliversStableEventId()
    {
        var id = await Pending();
        var publisher = new Publisher();
        await using (var db = fixture.CreateContext())
        {
            publisher.AfterAccept = async ct =>
            {
                // A server-side transaction abort models the acceptance/commit failure window.
                try
                {
                    await db.Database.ExecuteSqlRawAsync("SELECT 1 / 0", ct);
                }
                catch
                {
                }
            };
            await Assert.ThrowsAnyAsync<Exception>(() => new OutboxDispatcher(db, publisher, options, api.Clock).DispatchAsync());
        }

        Assert.Equal(OutboxMessageStatus.PENDING, (await Row(id)).Status);
        publisher.AfterAccept = null;
        await Dispatch(publisher);
        Assert.Equal(new[] { id, id }, publisher.Messages.Select(x => x.EventId));
    }

    private async Task<Account> Account()
    {
        await using var db = fixture.CreateContext();
        var account = TestData.Account();
        account.EmailVerifiedAt = api.Clock.GetUtcNow();
        db.Accounts.Add(account);
        db.AccountSecurityStates.Add(new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = api.Clock.GetUtcNow() });
        db.Sessions.Add(TestData.Session(account.AccountId));
        await db.SaveChangesAsync();
        return account;
    }

    private IntegrationEnvelope Event(Guid account, Guid target, bool association = true, bool grant = true) => new(Guid.NewGuid(), (association ? "AssociationAdminAccess" : "BusinessOwnerAccess") + (grant ? "GrantedV1" : "RevokedV1"), 1, association ? "platform-tenant-service" : "company-membership-service", "Account", account, api.Clock.GetUtcNow(), "event-test", null, association ? JsonSerializer.SerializeToElement(new { accountId = account, tenantId = target }) : JsonSerializer.SerializeToElement(new { accountId = account, companyId = target }));
    private async Task<InboxResult> Receive(IntegrationEnvelope e, string? producer = null)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IIntegrationEventReceiver>().ReceiveAsync(e, producer ?? e.ProducerService);
    }

    [Theory]
    [InlineData(true)]
    [Trait("Suite", "Messaging")]
    public async Task Trusted_role_event_atomic_idempotent_exact_scope_and_causation(bool association)
    {
        var account = await Account();
        var target = Guid.NewGuid();
        var e = Event(account.AccountId, target, association);
        Assert.Equal(InboxResult.Processed, await Receive(e));
        Assert.Equal(InboxResult.Duplicate, await Receive(e));
        await using var db = fixture.CreateContext();
        var assignment = Assert.Single(await db.AccountRoleAssignments.ToListAsync());
        Assert.Equal(target, assignment.TargetScopeId);
        Assert.Equal(association ? ScopeType.TENANT : ScopeType.COMPANY, assignment.TargetScopeType);
        Assert.Equal(RoleGrantSourceType.DOMAIN_EVENT, assignment.GrantSourceType);
        Assert.Equal(e.EventId, assignment.GrantSourceId);
        var inbox = await db.InboxMessages.SingleAsync();
        Assert.Equal(InboxMessageStatus.PROCESSED, inbox.Status);
        Assert.NotNull(inbox.ProcessedAt);
        var output = await db.OutboxMessages.SingleAsync();
        Assert.Equal(e.EventId, output.Payload.RootElement.GetProperty("_integration").GetProperty("causationId").GetGuid());
        Assert.Equal("event-test", output.Payload.RootElement.GetProperty("_integration").GetProperty("correlationId").GetString());
        Assert.Equal(association, (await db.Sessions.SingleAsync()).RevokedAt is not null);
        foreach (var altered in new[]
        {
            e with
            {
                Payload = Event(account.AccountId, Guid.NewGuid()).Payload
            },
            e with
            {
                PayloadVersion = 2
            },
            e with
            {
                ProducerService = "company-membership-service"
            },
            e with
            {
                EventType = "ArbitraryRoleGrant"
            }
        }

        )
            await Assert.ThrowsAsync<IamException>(() => Receive(altered));
        await Assert.ThrowsAsync<IamException>(() => Receive(Event(account.AccountId, Guid.NewGuid()), "untrusted"));
        var company = Guid.NewGuid();
        var business = Event(account.AccountId, company, false);
        Assert.Equal(InboxResult.Failed, await Receive(business));
        Assert.Single(await db.AccountRoleAssignments.AsNoTracking().ToListAsync());
        Assert.Equal(InboxResult.Processed, await Receive(Event(account.AccountId, target, association, false)));
        var concurrent = await Task.WhenAll(Receive(business), Receive(business));
        Assert.Contains(InboxResult.Processed, concurrent);
        Assert.Contains(InboxResult.Duplicate, concurrent);
        Assert.Equal(InboxResult.Processed, await Receive(Event(account.AccountId, company, false, false)));
        var assignments = await db.AccountRoleAssignments.AsNoTracking().ToListAsync();
        Assert.Equal(2, assignments.Count);
        Assert.Equal(RoleAssignmentStatus.REVOKED, assignments.Single(x => x.TargetScopeId == company).Status);
        Assert.Equal(RoleAssignmentStatus.REVOKED, assignments.Single(x => x.TargetScopeId == target).Status);
    }

    private sealed class FailAfterGrant(ISystemRoleAssignmentService inner, IAMDbContext db) : ISystemRoleAssignmentService
    {
        public async Task<AssignmentView> GrantAsync(SystemRoleGrant request, CancellationToken ct = default)
        {
            await inner.GrantAsync(request, ct);
            await db.SaveChangesAsync(ct);
            throw new InvalidOperationException("secret-after-business-effects");
        }

        public Task RevokeAsync(Guid id, RoleGrantSourceType source, string? reason, CancellationToken ct = default) => inner.RevokeAsync(id, source, reason, ct);
    }

    [Fact]
    [Trait("Suite", "Messaging")]
    public async Task Handler_failure_after_flushed_side_effects_rolls_back_role_session_stamp_and_outbox()
    {
        var account = await Account();
        var e = Event(account.AccountId, Guid.NewGuid());
        Guid stamp;
        await using (var before = fixture.CreateContext())
            stamp = (await before.AccountSecurityStates.SingleAsync()).SecurityStamp;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
            var receiver = new InboxReceiver(db, new FailAfterGrant(scope.ServiceProvider.GetRequiredService<ISystemRoleAssignmentService>(), db), options, scope.ServiceProvider.GetRequiredService<IntegrationContext>(), api.Clock);
            Assert.Equal(InboxResult.Failed, await receiver.ReceiveAsync(e, e.ProducerService));
        }

        await using var verify = fixture.CreateContext();
        Assert.Empty(await verify.AccountRoleAssignments.ToListAsync());
        Assert.Empty(await verify.OutboxMessages.ToListAsync());
        Assert.Null((await verify.Sessions.SingleAsync()).RevokedAt);
        Assert.Equal(stamp, (await verify.AccountSecurityStates.SingleAsync()).SecurityStamp);
        Assert.Equal("EVENT_PROCESSING_FAILED", (await verify.InboxMessages.SingleAsync()).LastError);
        Assert.Equal(InboxResult.Processed, await Receive(e));
    }
}
