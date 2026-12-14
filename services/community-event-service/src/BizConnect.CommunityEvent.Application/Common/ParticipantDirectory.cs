namespace BizConnect.CommunityEvent.Application.Common;
public sealed record ParticipantName(Guid? MembershipId, Guid CompanyId, string CompanyName, Guid? AccountId, string? AccountName);
public interface IParticipantDirectory
{
    Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenant, CancellationToken ct);
    Task<IReadOnlyList<ParticipantName>> ReadAsync(Guid tenant, Guid[] memberships, Guid[] companies, CancellationToken ct);
}
