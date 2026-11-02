using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
public sealed record MemberGetQuery(Guid tenant, Guid id) : IRequest<MemberProfile>;
