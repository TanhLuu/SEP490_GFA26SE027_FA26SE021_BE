using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember;
public sealed record DisplayMemberQuery(Membership member) : IRequest<MembershipSummary>;
