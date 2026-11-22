using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles;
public sealed record MemberAccount(string DisplayName, string Email, string? Phone);
