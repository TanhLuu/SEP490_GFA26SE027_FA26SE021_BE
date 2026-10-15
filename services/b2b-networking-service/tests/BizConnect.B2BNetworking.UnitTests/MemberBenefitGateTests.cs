using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.MembershipBenefits;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MemberBenefitGateTests
{
    private sealed class Boundary : IMemberBenefitBoundary
    {
        public int Consumed, Released; public bool Denied, Unavailable, ReleaseUnavailable;
        public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest r, CancellationToken ct)
        {
            if (Unavailable) throw new RequestFailure(503, "MEMBERSHIP_BENEFIT_UNAVAILABLE");
            if (Denied) throw new RequestFailure(403, "MEMBERSHIP_BENEFIT_NOT_INCLUDED");
            Consumed++; return Task.FromResult(new MemberBenefitResult(true, 5, Consumed, 5 - Consumed, null));
        }
        public Task ReleaseAsync(MemberBenefitRequest r, CancellationToken ct)
        { if (ReleaseUnavailable) throw new RequestFailure(503, "MEMBERSHIP_BENEFIT_UNAVAILABLE"); Released++; return Task.CompletedTask; }
        public Task RegisterExistingAsync(Guid t, Guid c, string code, IReadOnlyList<string> ids, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Queue : IMemberBenefitReleaseQueue
    { public int Count; public Task EnqueueAsync(MemberBenefitRequest r, CancellationToken ct) { Count++; return Task.CompletedTask; } }
    private static MemberBenefitRequest Request() => MemberBenefitGate.Reservation(Guid.NewGuid(), Guid.NewGuid(), "B2B_CONNECTION_REQUEST", "test", "resource");
    [Theory] [InlineData(true, false, 403)] [InlineData(false, true, 503)]
    public async Task DenialAndUnavailableNeverRunBusinessMutation(bool denied, bool unavailable, int status)
    {
        var boundary = new Boundary { Denied = denied, Unavailable = unavailable }; var queue = new Queue(); var gate = new MemberBenefitGate(boundary, queue);
        var called = false;
        var error = await Assert.ThrowsAsync<RequestFailure>(() => gate.ExecuteAsync([Request()], () => { called = true; return Task.FromResult(1); }, default));
        Assert.Equal(status, error.Status); Assert.False(called);
    }
    [Fact] public async Task FailedMutationReleasesReservation_ReleaseOutageQueuesCompensation()
    {
        var boundary = new Boundary(); var queue = new Queue(); var gate = new MemberBenefitGate(boundary, queue);
        await Assert.ThrowsAsync<InvalidOperationException>(() => gate.ExecuteAsync<int>([Request()], () => throw new InvalidOperationException(), default));
        Assert.Equal(1, boundary.Released);
        boundary.ReleaseUnavailable = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => gate.ExecuteAsync<int>([Request()], () => throw new InvalidOperationException(), default));
        Assert.Equal(1, queue.Count);
    }
    [Fact] public async Task ReusedConnectionProvenanceDoesNotKeepARequestCharge()
    {
        var boundary = new Boundary(); var gate = new MemberBenefitGate(boundary, new Queue());
        Assert.Equal(7, await gate.ExecuteAsync([Request()], () => Task.FromResult(7), default, _ => false));
        Assert.Equal(1, boundary.Released);
    }
}
