namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
/// <summary>What other services know about an association, read with Platform's machine credentials.</summary>
public interface ITenantLifecycleFacts
{
    /// <summary>The administrator's account in IAM. Throws <see cref="Common.ServiceUnavailableException"/> when IAM cannot answer.</summary>
    Task<AssociationAdministratorState> AdministratorAsync(Guid tenantId, Guid accountId, CancellationToken ct);
    /// <summary>Votes, events and event money; null when Community cannot answer.</summary>
    Task<TenantCommunityFacts?> CommunityAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Invoices and money received that no invoice accounts for; null when Billing cannot answer.</summary>
    Task<TenantBillingFacts?> BillingAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Companies that are members now; null when Company cannot answer.</summary>
    Task<int?> ActiveMembersAsync(Guid tenantId, CancellationToken ct);
}

/// <param name="CanSignIn">The account is active and its email is confirmed.</param>
/// <param name="Granted">This account can sign in and holds the administrator role of the association.</param>
public sealed record AssociationAdministratorState(Guid TenantId, Guid AccountId, bool Exists, bool CanSignIn, bool Granted);

/// <param name="OpenVotes">Votes open now: a suspension cancels them without a result.</param>
/// <param name="UpcomingEvents">Published events that have not started.</param>
/// <param name="RunningEvents">Events between their start and end.</param>
/// <param name="AwaitingOutcomeEvents">Ended while suspended with paid registrations and nobody checked in: held or not is not known yet.</param>
/// <param name="UnsettledPaidEvents">Not started events that already took money.</param>
/// <param name="UnrecordedRefunds">Paid registrations of cancelled events whose refund is not recorded.</param>
public sealed record TenantCommunityFacts(int OpenVotes, int UpcomingEvents, int RunningEvents, int AwaitingOutcomeEvents, int UnsettledPaidEvents, int UnrecordedRefunds);
public sealed record TenantBillingFacts(int PendingInvoices, int UnreconciledPayments);
