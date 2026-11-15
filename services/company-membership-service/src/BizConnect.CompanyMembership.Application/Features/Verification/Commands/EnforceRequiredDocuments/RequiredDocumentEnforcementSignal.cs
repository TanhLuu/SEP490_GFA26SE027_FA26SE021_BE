namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
/// <summary>
/// Wakes the enforcement pass early: a document type the Super Admin has just made required reaches the companies
/// lacking it at once instead of on the next timed pass. Several wakes before a pass collapse into one.
/// </summary>
public sealed class RequiredDocumentEnforcementSignal
{
    private readonly SemaphoreSlim pending = new(0, 1);

    public void Wake()
    {
        try { pending.Release(); }
        catch (SemaphoreFullException) { }
    }

    /// <summary>Completes on a wake or when <paramref name="timeout"/> elapses, whichever comes first.</summary>
    public Task WaitAsync(TimeSpan timeout, CancellationToken ct) => pending.WaitAsync(timeout, ct);
}
