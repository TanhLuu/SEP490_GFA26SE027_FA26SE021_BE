using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public sealed class InvitationCreateInput
{
    public Guid? ClientRequestId { get; init; }
    public Guid CompanyId { get; init; }
    /// <summary>Response deadline, at most the end of the 30th day (Vietnam time); empty means that latest deadline.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }
}
