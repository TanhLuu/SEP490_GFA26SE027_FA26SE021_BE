namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
public sealed record MembershipTermCandidate(Guid MembershipId, Guid TenantId);
public interface IMembershipMaintenanceStore
{
    Task<MembershipTermCandidate[]> ScheduledAsync(DateTimeOffset now, CancellationToken ct);
    Task<MembershipTermCandidate[]> ExpiredAsync(DateTimeOffset now, CancellationToken ct);
    Task<Guid[]> PendingPaymentsAsync(int offset, CancellationToken ct);
    Task<Guid[]> OverduePurchasesAsync(DateTimeOffset now, Guid[] skip, CancellationToken ct);
    Task<Guid[]> AiTenantsAsync(Guid? after, CancellationToken ct);
}
