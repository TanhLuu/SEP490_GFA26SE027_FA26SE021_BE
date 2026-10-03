using BizConnect.Contracts.Iam.V1;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class IamOutboxDispatcherTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SuccessOrAlreadyApplied_PublishesWithoutRetry(bool succeeded, bool alreadyApplied)
    {
        var repository = new StubRepository();
        var iam = new StubIam(() => IamTenantAccessFailureClassifier.EnsureSuccess(
            new AssociationAdminAccessResponse { Succeeded = succeeded, AlreadyApplied = alreadyApplied }));

        var result = await CreateDispatcher(repository, iam).DispatchDueAsync(default);

        Assert.Equal(1, result.Published);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, repository.Message.Status);
        Assert.Equal(Now, repository.Message.PublishedAt);
        Assert.Null(repository.Message.NextAttemptAt);
        Assert.Null(repository.Message.ClaimToken);
        Assert.Null(repository.Message.LeaseUntil);
        Assert.Equal(0, repository.Message.RetryCount);
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    public async Task TransientGrpcFailure_SchedulesBackoffAndCanEventuallyPublish(StatusCode status)
    {
        var repository = new StubRepository();
        var clock = new TestClock(Now);
        var iam = new StubIam(() => throw IamTenantAccessFailureClassifier.MapTransportFailure(
            new RpcException(new Status(status, "private diagnostic"))));
        var dispatcher = CreateDispatcher(repository, iam, clock);

        Assert.Equal(1, (await dispatcher.DispatchDueAsync(default)).Failed);
        Assert.Equal(OutboxMessageStatus.FAILED, repository.Message.Status);
        Assert.Equal(1, repository.Message.RetryCount);
        Assert.Equal(Now.AddSeconds(5), repository.Message.NextAttemptAt);
        Assert.Null(repository.Message.ClaimToken);
        Assert.Null(repository.Message.LeaseUntil);
        Assert.Equal(0, (await dispatcher.DispatchDueAsync(default)).Attempted);
        clock.Now = Now.AddSeconds(5);
        Assert.Equal(1, (await dispatcher.DispatchDueAsync(default)).Failed);
        Assert.Equal(2, repository.Message.RetryCount);
        Assert.Equal(Now.AddSeconds(15), repository.Message.NextAttemptAt);
        iam.Deliver = () => { };
        clock.Now = Now.AddSeconds(15);
        Assert.Equal(1, (await dispatcher.DispatchDueAsync(default)).Published);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, repository.Message.Status);
        Assert.Null(repository.Message.LastError);
    }

    [Theory]
    [InlineData("ROLE_ALREADY_ASSIGNED")]
    [InlineData("ACCOUNT_INVALID_STATE")]
    [InlineData("FUTURE_UNDOCUMENTED_CODE")]
    [InlineData("")]
    public async Task BusinessRejection_IsTerminalAndDoesNotLeakRemoteMessage(string errorCode)
    {
        var repository = new StubRepository();
        var clock = new TestClock(Now);
        var iam = new StubIam(() => IamTenantAccessFailureClassifier.EnsureSuccess(
            new AssociationAdminAccessResponse
            {
                ErrorCode = errorCode,
                Message = "password=secret access_token=secret\n at IAM.Internal.StackTrace"
            }));
        var dispatcher = CreateDispatcher(repository, iam, clock);

        Assert.Equal(1, (await dispatcher.DispatchDueAsync(default)).Failed);

        Assert.Equal(OutboxMessageStatus.FAILED, repository.Message.Status);
        Assert.Null(repository.Message.NextAttemptAt);
        Assert.Null(repository.Message.PublishedAt);
        Assert.Null(repository.Message.ClaimToken);
        Assert.Null(repository.Message.LeaseUntil);
        Assert.Equal(1, repository.Message.RetryCount);
        Assert.Contains(string.IsNullOrEmpty(errorCode) ? "IAM_REJECTION_UNSPECIFIED" : errorCode,
            repository.Message.LastError);
        Assert.DoesNotContain("secret", repository.Message.LastError);
        Assert.DoesNotContain("StackTrace", repository.Message.LastError);
        clock.Now = Now.AddYears(1);
        Assert.Equal(0, (await dispatcher.DispatchDueAsync(default)).Attempted);
        Assert.Equal(1, iam.Calls);
    }

    [Fact]
    public void RejectionWithUnsafeCode_UsesSafeFallback()
    {
        var exception = new IamCommandRejectedException("ROLE_ALREADY_ASSIGNED\npassword=secret");
        Assert.Equal("IAM_REJECTION_UNSPECIFIED", exception.ErrorCode);
        Assert.DoesNotContain("secret", exception.Message);
    }

    [Fact]
    public async Task UnclassifiedFailure_FailsClosedWithoutAutomaticRetry()
    {
        var repository = new StubRepository();
        var iam = new StubIam(() => throw new InvalidOperationException("private diagnostic"));

        await CreateDispatcher(repository, iam).DispatchDueAsync(default);

        Assert.Contains("IAM_DISPATCH_UNCLASSIFIED", repository.Message.LastError);
        Assert.DoesNotContain("private diagnostic", repository.Message.LastError);
        Assert.Null(repository.Message.NextAttemptAt);
    }

    [Fact]
    public async Task TransientFailure_StopsAtConfiguredRetryLimit()
    {
        var repository = new StubRepository();
        var clock = new TestClock(Now);
        var iam = new StubIam(() => throw new ServiceUnavailableException("unavailable"));
        var dispatcher = CreateDispatcher(repository, iam, clock);
        for (var attempt = 0; attempt < 8; attempt++)
        {
            Assert.Equal(1, (await dispatcher.DispatchDueAsync(default)).Failed);
            clock.Now = repository.Message.NextAttemptAt!.Value;
        }

        Assert.Equal(0, (await dispatcher.DispatchDueAsync(default)).Attempted);
        Assert.Equal(8, repository.Message.RetryCount);
    }

    [Fact]
    public async Task PublicationPersistenceFailure_PropagatesAndRetainsRecoverableLease()
    {
        var repository = new StubRepository { FailPublication = true };
        var iam = new StubIam(() => { });
        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateDispatcher(repository, iam).DispatchDueAsync(default));
        Assert.Equal(1, iam.Calls);
        Assert.Equal(OutboxMessageStatus.PENDING, repository.Message.Status);
        Assert.NotNull(repository.Message.ClaimToken);
        Assert.Equal(Now.AddSeconds(30), repository.Message.LeaseUntil);
        Assert.Equal(0, repository.Message.RetryCount);
        Assert.Null(repository.Message.LastError);
    }

    [Fact]
    public async Task PauseAfterClaim_InsufficientLeaseBudget_DoesNotStartRemoteCall()
    {
        var clock = new TestClock(Now);
        var repository = new StubRepository { AfterClaim = () => clock.Now = Now.AddSeconds(16) };
        var iam = new StubIam(() => { });
        var result = await CreateDispatcher(repository, iam, clock).DispatchDueAsync(default);
        Assert.Equal(0, iam.Calls);
        Assert.Equal(1, result.Attempted);
        Assert.Equal(0, result.Failed);
        Assert.NotNull(repository.Message.ClaimToken);
    }

    [Fact]
    public async Task CallerCancellationDuringRemoteCall_PreservesClaimWithoutClassifyingAsRejection()
    {
        using var cancellation = new CancellationTokenSource();
        var repository = new StubRepository();
        var iam = new StubIam(() => { cancellation.Cancel(); cancellation.Token.ThrowIfCancellationRequested(); });
        await Assert.ThrowsAsync<OperationCanceledException>(() => CreateDispatcher(repository, iam).DispatchDueAsync(cancellation.Token));
        Assert.Equal(OutboxMessageStatus.PENDING, repository.Message.Status);
        Assert.NotNull(repository.Message.ClaimToken);
        Assert.Equal(0, repository.Message.RetryCount);
        Assert.Null(repository.Message.LastError);
    }

    [Fact]
    public async Task ReclaimedDuringRemoteCall_ReportsNoPublicationAndKeepsNewOwner()
    {
        var repository = new StubRepository();
        var nextOwner = Guid.NewGuid();
        var iam = new StubIam(() => repository.Message.Claim(nextOwner, Now.AddSeconds(30), TimeSpan.FromSeconds(30)));
        var result = await CreateDispatcher(repository, iam).DispatchDueAsync(default);
        Assert.Equal(1, result.Attempted);
        Assert.Equal(0, result.Published);
        Assert.Equal(0, result.Failed);
        Assert.Equal(nextOwner, repository.Message.ClaimToken);
        Assert.Equal(OutboxMessageStatus.PENDING, repository.Message.Status);
    }

    private static IamOutboxDispatcher CreateDispatcher(StubRepository repository, StubIam iam, TestClock? clock = null) =>
        new(repository, iam, clock ?? new TestClock(Now), Options.Create(new OutboxProcessorOptions()),
            NullLogger<IamOutboxDispatcher>.Instance);

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class StubIam(Action deliver) : IIamTenantAccessService
    {
        public Action Deliver { get; set; } = deliver;
        public int Calls { get; private set; }
        public Task PrepareAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct)
        {
            Calls++;
            Deliver();
            return Task.CompletedTask;
        }
        public Task ActivateAssociationAdminAccessAsync(Guid commandId, Guid accountId, Guid tenantId, CancellationToken ct) =>
            PrepareAssociationAdminAccessAsync(commandId, accountId, tenantId, ct);
    }

    private sealed class StubRepository : IOutboxMessageRepository
    {
        public bool FailPublication { get; init; }
        public Action? AfterClaim { get; init; }
        public OutboxMessage Message { get; } = Application.Integration.AssociationAdminAccessRequest.Create(
            IntegrationEventTypes.AssociationAdminAccessPreparationRequested, Guid.NewGuid(), Guid.NewGuid(), Now);

        public Task<IReadOnlyList<OutboxMessage>> ClaimDueAsync(DateTimeOffset now, int batchSize, int maxRetryCount, TimeSpan leaseDuration, CancellationToken ct)
        {
            Assert.Equal(1, batchSize);
            if (Message.RetryCount < maxRetryCount
                && (Message.Status == OutboxMessageStatus.PENDING
                    || (Message.Status == OutboxMessageStatus.FAILED && Message.NextAttemptAt.HasValue))
                && (!Message.NextAttemptAt.HasValue || Message.NextAttemptAt <= now)
                && (!Message.ClaimToken.HasValue || Message.LeaseUntil <= now))
            {
                Message.Claim(Guid.NewGuid(), now, leaseDuration);
                AfterClaim?.Invoke();
                return Task.FromResult<IReadOnlyList<OutboxMessage>>([Message]);
            }
            return Task.FromResult<IReadOnlyList<OutboxMessage>>([]);
        }

        public Task<bool> MarkPublishedAsync(Guid eventId, Guid claimToken, DateTimeOffset at, CancellationToken ct)
        {
            if (FailPublication) throw new InvalidOperationException("Simulated completion write failure.");
            if (Message.ClaimToken != claimToken) return Task.FromResult(false);
            Message.MarkPublished(at);
            return Task.FromResult(true);
        }
        public Task<bool> MarkFailedAsync(Guid eventId, Guid claimToken, string error, DateTimeOffset at, TimeSpan retryDelay, CancellationToken ct)
        {
            if (Message.ClaimToken != claimToken) return Task.FromResult(false);
            Message.MarkFailed(error, at, retryDelay);
            return Task.FromResult(true);
        }
        public Task<bool> MarkTerminalFailureAsync(Guid eventId, Guid claimToken, string error, CancellationToken ct)
        {
            if (Message.ClaimToken != claimToken) return Task.FromResult(false);
            Message.MarkTerminalFailure(error);
            return Task.FromResult(true);
        }
    }
}
