using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
public sealed record MembershipInvitationView(MembershipInvitation Invitation, MembershipInvitationStatus EffectiveStatus, string? CompanyName = null);
