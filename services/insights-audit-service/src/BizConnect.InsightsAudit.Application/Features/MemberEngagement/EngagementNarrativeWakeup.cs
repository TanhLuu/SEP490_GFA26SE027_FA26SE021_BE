namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <summary>Wakes idle narrative workers in this process as soon as a job is queued; other hosts still poll.</summary>
public sealed class EngagementNarrativeWakeup
{
    private TaskCompletionSource signal = New();
    private static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    /// <summary>Completes on the next <see cref="Notify"/>. Read it before looking for work so no wakeup is missed.</summary>
    public Task Next => Volatile.Read(ref signal).Task;
    public void Notify() => Interlocked.Exchange(ref signal, New()).TrySetResult();
}
