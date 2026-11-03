using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
/// No status, actor, version or other caller-controlled system field exists for invitation responses.
 // Intentionally empty, not dead code: binding the (optional) body to it with strict JSON rejects any field a caller
// tries to set, such as respondedByAccountId or status (mass assignment).
public sealed class InvitationCommand
{
}
