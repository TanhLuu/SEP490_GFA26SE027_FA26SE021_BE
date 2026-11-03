using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public sealed class InvitationCreateInput
{
    public Guid? ClientRequestId { get; init; }
    public Guid CompanyId { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}
