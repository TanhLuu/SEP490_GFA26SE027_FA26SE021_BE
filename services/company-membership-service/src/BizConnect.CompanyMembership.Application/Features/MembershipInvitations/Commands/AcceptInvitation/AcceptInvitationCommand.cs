using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;

public sealed record AcceptInvitationCommand(Guid CompanyId, Guid InvitationId) : ICommand<InvitationAcceptanceView>;
