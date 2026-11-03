using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record TypedTarget(string Type, Guid Id);
