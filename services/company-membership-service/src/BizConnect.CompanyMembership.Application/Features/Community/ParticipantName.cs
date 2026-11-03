using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record ParticipantName(Guid? MembershipId, Guid CompanyId, string CompanyName, Guid? AccountId, string? AccountName);
