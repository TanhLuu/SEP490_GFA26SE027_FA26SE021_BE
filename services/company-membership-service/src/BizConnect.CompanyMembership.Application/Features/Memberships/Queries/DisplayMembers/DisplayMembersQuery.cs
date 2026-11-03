using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers;
public sealed record DisplayMembersQuery(MembershipPage<Membership> page) : IRequest<MembershipPage<MembershipSummary>>;
