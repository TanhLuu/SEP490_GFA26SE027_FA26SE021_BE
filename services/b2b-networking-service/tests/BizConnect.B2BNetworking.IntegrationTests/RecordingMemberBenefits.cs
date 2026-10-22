using System.Collections.Concurrent;
using BizConnect.B2BNetworking.Application.MembershipBenefits;

namespace BizConnect.B2BNetworking.IntegrationTests;

// Explicit fixture for tests whose subject is not the remote Company quota API.
// Benefit denial and compensation remain covered by MemberBenefitGateTests.
internal sealed class RecordingMemberBenefits : IMemberBenefitBoundary
{
    public ConcurrentQueue<MemberBenefitRequest> Consumed { get; } = new();
    public ConcurrentQueue<MemberBenefitRequest> Released { get; } = new();
    public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        Consumed.Enqueue(request);
        return Task.FromResult(new MemberBenefitResult(true, null, 0, null, null));
    }
    public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        Released.Enqueue(request);
        return Task.CompletedTask;
    }
    public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct)
        => Task.CompletedTask;
}
