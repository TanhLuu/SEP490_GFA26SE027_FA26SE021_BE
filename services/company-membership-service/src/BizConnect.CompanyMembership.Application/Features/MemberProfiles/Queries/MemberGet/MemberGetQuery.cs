using MediatR;

using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;
public sealed record MemberGetQuery(Guid tenant, Guid id) : IRequest<MemberProfile>;
