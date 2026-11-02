using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;

public sealed record CancelInvitationCommand(Guid TenantId, Guid InvitationId) : ICommand<MembershipInvitationView>, ITenantMutation;
