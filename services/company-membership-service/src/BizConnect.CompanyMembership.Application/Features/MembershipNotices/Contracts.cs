using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices;
public interface IReminderScanStore
{
    Task<Dictionary<Guid, int[]>> PoliciesAsync(CancellationToken ct);
    Task<Membership[]> MembersAsync(DateTimeOffset now, DateTimeOffset horizon, CancellationToken ct);
    Task<CompanyVerificationCase[]> VerificationsAsync(DateTimeOffset now, DateTimeOffset horizon, CancellationToken ct);
    Task<int> InsertAsync(OutboxMessage fact, DateTimeOffset now, CancellationToken ct);
}
