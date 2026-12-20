using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.RequestConnection;

/// <summary>
/// A company owner requests or retries a connection to another eligible company with a valid source context.
/// Pending duplicates, self/empty pairs, blocked partners, revoked membership, invalid event/business-need or
/// introduction context and exhausted allowance are rejected; retries require the exact cooldown boundary and
/// failed attempts compensate their allowance reservation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RequestConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private sealed class ProofVerifier(Guid eventId, Guid tenant, CompanyPair pair, bool allowsCrossAssociation) : IEventConnectionVerifier
    {
        public Task<EventContextProof> VerifyAsync(Guid id, Guid tenantId, Guid from, Guid to, CancellationToken ct) =>
            Task.FromResult(new EventContextProof(eventId, tenant, pair, allowsCrossAssociation));
    }

    private Task<ConnectionView> Request(Guid? target = null, string source = "DIRECT", Guid? reference = null,
        string? reason = null, Guid? company = null, Guid? tenant = null, NetworkingOptions? options = null,
        IEventConnectionVerifier? verifier = null, TestActor? actor = null) =>
        new RequestConnectionCommandHandler(_w.Requests(options, verifier))
            .Handle(new RequestConnectionCommand(company ?? _w.A, target ?? _w.B, tenant ?? _w.Tenant, source, reference, reason), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RequestsConnectionWithContextHistoryOutboxAndAllowance()
    {
        var view = await Request(reason: "  Met at the expo  ");

        var connection = Assert.Single(_w.Networking.Connections);
        var pair = CompanyPairRules.Create(_w.A, _w.B);
        Assert.Equal((pair.CompanyAId, pair.CompanyBId, _w.A, "PENDING", 0L),
            (connection.CompanyAId, connection.CompanyBId, connection.RequestedByCompanyId, view.Status, view.Version));
        var history = Assert.Single(_w.Networking.History);
        Assert.Null(history.FromStatus);
        Assert.Equal((ConnectionStatus.PENDING, _w.Actor.AccountId!.Value, "Met at the expo"),
            (history.ToStatus, history.ChangedByAccountId, history.Reason));
        var context = Assert.Single(_w.Networking.Contexts);
        Assert.Equal((_w.Tenant, ConnectionSourceType.DIRECT), (context.TenantId, context.SourceType));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionRequested.v1", _w.Outbox.Types);
        var consumed = Assert.Single(_w.Benefits.ConsumeRequests);
        Assert.Equal((_w.Tenant, _w.A, "B2B_CONNECTION_REQUEST", $"connection:{connection.ConnectionId:N}", connection.ConnectionId.ToString("N")),
            (consumed.TenantId, consumed.CompanyId, consumed.BenefitCode, consumed.IdempotencyKey, consumed.SourceReference));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SelfConnectionIsRejected()
    {
        await Expect.Failure(() => Request(target: _w.A), "INVALID_CONNECTION_PAIR", 400);

        Assert.Empty(_w.Networking.Connections);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SameTenantMembershipIsRequiredAndFailedAttemptIsCompensated()
    {
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(() => Request(), "SAME_TENANT_MEMBERSHIP_REQUIRED", 403);

        Assert.Empty(_w.Networking.Connections);
        Assert.Empty(_w.Networking.History);
        Assert.Empty(_w.Outbox.Messages);
        Assert.Single(_w.Benefits.Released);
        Assert.StartsWith("compensate:", _w.Benefits.Released[0].IdempotencyKey);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EventSourceRequiresMatchingProof()
    {
        var eventId = Guid.NewGuid();
        var verifier = new ProofVerifier(Guid.NewGuid(), _w.Tenant, CompanyPairRules.Create(_w.A, _w.B), true);

        await Expect.Failure(() => Request(source: "EVENT", reference: eventId, verifier: verifier), "EVENT_CONTEXT_PROOF_REQUIRED", 403);

        Assert.Empty(_w.Networking.Connections);
        Assert.Single(_w.Benefits.Released);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DuplicatePendingRequestIsRejectedWithoutNewWrites()
    {
        _w.Connection(ConnectionStatus.PENDING);

        await Expect.Failure(() => Request(), "CONNECTION_PAIR_ALREADY_PENDING", 409);

        Assert.Single(_w.Networking.Connections);
        Assert.Empty(_w.Networking.History);
        Assert.Empty(_w.Outbox.Messages);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RequesterCannotRetryDeclinedConnectionBeforeCooldown()
    {
        var connection = _w.Connection(ConnectionStatus.DECLINED);
        _w.Clock.UtcNow = connection.ClosedAt!.Value.AddSeconds(899);

        await Expect.Failure(() => Request(), "CONNECTION_RETRY_COOLDOWN", 409);

        Assert.Equal(ConnectionStatus.DECLINED, connection.Status);
        Assert.Single(_w.Benefits.Released);
        Assert.StartsWith("compensate:", _w.Benefits.Released[0].IdempotencyKey);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task RetryAtExactCooldownBoundaryReopensSameConnection()
    {
        var connection = _w.Connection(ConnectionStatus.DECLINED);
        var expectedVersion = connection.Version + 1;
        _w.Clock.UtcNow = connection.ClosedAt!.Value.AddSeconds(900);

        var view = await Request();

        Assert.Equal((connection.ConnectionId, "PENDING", expectedVersion, _w.A), (view.ConnectionId, view.Status, view.Version, view.RequestedByCompanyId));
        Assert.Single(_w.Networking.Connections);
        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Null(connection.ClosedAt);
        Assert.Single(_w.Networking.Contexts);
        Assert.Single(_w.Networking.History);
        Assert.Equal(1, _w.Benefits.Consumed);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ConnectionBlockedByTargetCannotBeRequested()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        connection.Transition(_w.B, ConnectionStatus.BLOCKED, connection.Version, TestData.T0);

        await Expect.Failure(() => Request(), "CONNECTION_UNAVAILABLE", 409);

        Assert.Equal(ConnectionStatus.BLOCKED, connection.Status);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExhaustedAllowanceLeavesNoConnection()
    {
        _w.Benefits.Allowed = false;

        await Expect.Failure(() => Request(), "MEMBERSHIP_BENEFIT_LIMIT_REACHED", 403);

        Assert.Empty(_w.Networking.Connections);
        Assert.Empty(_w.Networking.History);
        Assert.Empty(_w.Outbox.Messages);
        Assert.Single(_w.Benefits.ConsumeRequests);
    }
}
