using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations;
public sealed record DisplayInvitationsQuery(MembershipPage<MembershipInvitationView> page) : IRequest<MembershipPage<MembershipInvitationView>>;
