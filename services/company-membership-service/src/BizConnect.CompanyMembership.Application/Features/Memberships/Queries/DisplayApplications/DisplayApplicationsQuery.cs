using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayApplications;
public sealed record DisplayApplicationsQuery(MembershipPage<MembershipApplication> page) : IRequest<MembershipPage<MembershipApplicationSummary>>;
