using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;

public sealed record TransitionMembershipCommand(Guid TenantId, Guid MembershipId, MembershipStatus Target, MembershipActionInput Input) : ICommand<Membership>, ITenantMutation;
